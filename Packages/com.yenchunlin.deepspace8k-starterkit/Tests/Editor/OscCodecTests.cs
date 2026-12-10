// Deep Space 8K Unity Starter Kit — tests for the OSC reader/writer.

using System.Collections.Generic;
using DeepSpaceKit.Osc;
using DeepSpaceKit.Tuio;
using NUnit.Framework;

namespace DeepSpaceKit.Tests
{
    public class OscCodecTests
    {
        [Test]
        public void Message_RoundTrip_KeepsAddressAndTypedValues()
        {
            var original = new OscMessage("/tuio/2Dcur", "set", 7, 0.25f, 0.75f);
            var parsed = new List<OscMessage>();

            Assert.IsTrue(OscCodec.TryParsePacket(OscCodec.EncodeMessage(original), parsed));
            Assert.AreEqual(1, parsed.Count);
            Assert.AreEqual("/tuio/2Dcur", parsed[0].Address);
            Assert.AreEqual("set", parsed[0].Values[0]);
            Assert.AreEqual(7, parsed[0].Values[1]);
            Assert.AreEqual(0.25f, (float)parsed[0].Values[2], 1e-6f);
            Assert.AreEqual(0.75f, (float)parsed[0].Values[3], 1e-6f);
        }

        [Test]
        public void Bundle_WithSeveralMessages_ParsesAllInOrder()
        {
            var messages = new List<OscMessage>
            {
                new OscMessage("/a", 1), new OscMessage("/b", "two"), new OscMessage("/c", 3f),
            };
            var parsed = new List<OscMessage>();
            Assert.IsTrue(OscCodec.TryParsePacket(OscCodec.EncodeBundle(messages), parsed));
            CollectionAssert.AreEqual(new[] { "/a", "/b", "/c" }, parsed.ConvertAll(m => m.Address));
        }

        [Test]
        public void TruncatedPacket_ReturnsFalse_DoesNotThrow_KeepsCompleteMessages()
        {
            var messages = new List<OscMessage> { new OscMessage("/ok", 1), new OscMessage("/cut", 2, 3, 4) };
            byte[] full = OscCodec.EncodeBundle(messages);
            var truncated = new byte[full.Length - 6];
            System.Array.Copy(full, truncated, truncated.Length);

            var parsed = new List<OscMessage>();
            bool ok = true;
            Assert.DoesNotThrow(() => ok = OscCodec.TryParsePacket(truncated, parsed));
            Assert.IsFalse(ok);
            Assert.AreEqual(1, parsed.Count, "the complete first message is still delivered");
            Assert.AreEqual("/ok", parsed[0].Address);
        }

        [Test]
        public void Garbage_ReturnsFalse_DoesNotThrow()
        {
            var random = new System.Random(42);
            for (int i = 0; i < 500; i++)
            {
                var data = new byte[random.Next(0, 200)];
                random.NextBytes(data);
                if (data.Length > 0 && random.Next(2) == 0) data[0] = (byte)(random.Next(2) == 0 ? '/' : '#');
                Assert.DoesNotThrow(() => OscCodec.TryParsePacket(data, new List<OscMessage>()));
            }
        }

        /// <summary>
        /// Regression test for the July 2026 Bubble Tea freeze: the real tracker's bundle for 8 people is larger
        /// than the 512-byte receive limit that the Bubble Tea scene used, so every packet was dropped.
        /// The kit must parse bundles of any size.
        /// </summary>
        [TestCase(8)]
        [TestCase(20)]
        [TestCase(60)]
        public void RealTrackerStyleFrame_AnySize_ParsesCompletely(int people)
        {
            var points = new List<TuioPoint>();
            for (int i = 0; i < people; i++) points.Add(new TuioPoint(100 + i, i / (float)people, 0.5f));
            byte[] packet = TuioFrameBuilder.BuildPacket(points, 1);

            if (people >= 8) Assert.Greater(packet.Length, 512, "8+ people exceed the old 512-byte limit");

            var parsed = new List<OscMessage>();
            Assert.IsTrue(OscCodec.TryParsePacket(packet, parsed));
            Assert.AreEqual(people + 3, parsed.Count, "source + alive + one set per person + fseq");
        }

        [Test]
        public void OscMessage_TryGetFloat_AcceptsInts_RejectsNaNAndStrings()
        {
            var m = new OscMessage("/x", 3, float.NaN, "s", 1.5f);
            Assert.IsTrue(m.TryGetFloat(0, out float a)); Assert.AreEqual(3f, a);
            Assert.IsFalse(m.TryGetFloat(1, out _));
            Assert.IsFalse(m.TryGetFloat(2, out _));
            Assert.IsTrue(m.TryGetFloat(3, out float d)); Assert.AreEqual(1.5f, d);
            Assert.IsFalse(m.TryGetFloat(9, out _), "out of range");
        }

        // ---------------------------------------------------------------- edge cases (added in the core-tests review)

        /// <summary>Builds raw OSC bytes by hand (big-endian), to test packets the kit's own writer never produces.</summary>
        static byte[] Bytes(params object[] parts)
        {
            var b = new List<byte>();
            foreach (object p in parts)
            {
                if (p is string s)
                {
                    foreach (char c in s) b.Add((byte)c);
                    b.Add(0);
                    while (b.Count % 4 != 0) b.Add(0);
                }
                else if (p is int i) { b.Add((byte)(i >> 24)); b.Add((byte)(i >> 16)); b.Add((byte)(i >> 8)); b.Add((byte)i); }
                else if (p is byte[] raw) b.AddRange(raw);
            }
            return b.ToArray();
        }

        [Test]
        public void NestedBundle_IsFlattened_InOrder()
        {
            byte[] inner = OscCodec.EncodeBundle(new List<OscMessage> { new OscMessage("/b", 2), new OscMessage("/c", 3) });
            byte[] first = OscCodec.EncodeMessage(new OscMessage("/a", 1));
            byte[] outer = Bytes("#bundle", 0, 1, first.Length, first, inner.Length, inner);
            var parsed = new List<OscMessage>();
            Assert.IsTrue(OscCodec.TryParsePacket(outer, parsed));
            CollectionAssert.AreEqual(new[] { "/a", "/b", "/c" }, parsed.ConvertAll(m => m.Address));
        }

        [Test]
        public void Message_WithoutTypeTagString_HasNoValues()
        {
            var parsed = new List<OscMessage>();
            Assert.IsTrue(OscCodec.TryParsePacket(Bytes("/ping"), parsed));
            Assert.AreEqual("/ping", parsed[0].Address);
            Assert.AreEqual(0, parsed[0].Count);
        }

        [Test]
        public void OtherTypes_DoubleLongBlobBoolNil_AreRead()
        {
            long bits = System.BitConverter.DoubleToInt64Bits(2.5);
            byte[] packet = Bytes("/t", ",dhbTFNi", (int)(bits >> 32), (int)bits, 0, 7, 3, new byte[] { 9, 8, 7, 0 }, 42);
            var parsed = new List<OscMessage>();
            Assert.IsTrue(OscCodec.TryParsePacket(packet, parsed));
            var v = parsed[0].Values;
            Assert.AreEqual(2.5, (double)v[0], 1e-12);
            Assert.AreEqual(7L, (long)v[1]);
            CollectionAssert.AreEqual(new byte[] { 9, 8, 7 }, (byte[])v[2]);
            Assert.AreEqual(true, v[3]);
            Assert.AreEqual(false, v[4]);
            Assert.IsNull(v[5]);
            Assert.AreEqual(42, v[6], "values after a padded blob are still aligned");
        }

        [Test]
        public void UnknownTypeTag_RejectsThatMessage_KeepsEarlierOnes()
        {
            byte[] good = OscCodec.EncodeMessage(new OscMessage("/good", 1));
            byte[] bad = Bytes("/bad", ",iX", 1, 2);
            var parsed = new List<OscMessage>();
            Assert.IsFalse(OscCodec.TryParsePacket(Bytes("#bundle", 0, 1, good.Length, good, bad.Length, bad), parsed));
            CollectionAssert.AreEqual(new[] { "/good" }, parsed.ConvertAll(m => m.Address));
        }

        [TestCase(-4)]
        [TestCase(0)]
        [TestCase(6)]          // not a multiple of 4
        [TestCase(100000)]     // larger than the packet
        public void BundleElement_WithBadSize_IsRejected_WithoutThrowing(int size)
        {
            byte[] packet = Bytes("#bundle", 0, 1, size, "/x", ",i", 1);
            var parsed = new List<OscMessage>();
            Assert.IsFalse(OscCodec.TryParsePacket(packet, parsed));
            Assert.AreEqual(0, parsed.Count);
        }

        [Test]
        public void StringWithoutTerminator_IsRejected()
        {
            var parsed = new List<OscMessage>();
            Assert.IsFalse(OscCodec.TryParsePacket(new byte[] { (byte)'/', (byte)'a', (byte)'b', (byte)'c' }, parsed));
            Assert.AreEqual(0, parsed.Count);
        }

        [Test]
        public void DeeplyNestedBundles_StopAtDepthLimit_WithoutStackOverflow()
        {
            byte[] packet = OscCodec.EncodeMessage(new OscMessage("/deep", 1));
            for (int i = 0; i < 50; i++) packet = Bytes("#bundle", 0, 1, packet.Length, packet);
            var parsed = new List<OscMessage>();
            Assert.DoesNotThrow(() => OscCodec.TryParsePacket(packet, parsed));
            Assert.AreEqual(0, parsed.Count);
        }

        [Test]
        public void OffsetAndLength_ParseOnlyThatSlice()
        {
            byte[] message = OscCodec.EncodeMessage(new OscMessage("/slice", 5));
            var buffer = new byte[message.Length + 12];
            System.Array.Copy(message, 0, buffer, 8, message.Length);
            var parsed = new List<OscMessage>();
            Assert.IsTrue(OscCodec.TryParsePacket(buffer, 8, message.Length, parsed));
            Assert.AreEqual("/slice", parsed[0].Address);
            Assert.IsFalse(OscCodec.TryParsePacket(buffer, 8, buffer.Length, parsed), "slice past the end of the array");
        }
    }
}
