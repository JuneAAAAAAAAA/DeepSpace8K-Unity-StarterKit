// Deep Space 8K Unity Starter Kit
// OSC 1.0 packet reader and writer.
//
// Written from the OSC 1.0 specification (https://opensoundcontrol.stanford.edu/spec-1_0.html).
// Design goals, learned from running Bubble Tea in the Deep Space in 2026:
//  * a datagram of ANY size is parsed (the real tracker sends one bundle per frame, and the
//    bundle grows by roughly 60 bytes per tracked person);
//  * every read is bounds-checked, so a truncated or malformed packet is skipped instead of
//    throwing (one bad packet must never stop tracking for everybody);
//  * no Unity dependency, so it can be unit-tested and reused in tools.
//
// Relation to the earlier code: Tiago Martins' OSCMessage.cs
// had no bounds checks. Yenchun Lin added them in Bubble Tea (Assets/Scripts/OSC Utils/OSCMessage.cs,
// ExtractMessages: "start >= length", "index + 4 <= length", "messageSize < 0 || messageEnd > length").
// The kit keeps exactly those guards (tagged below) and applies the same idea to every value read.

using System;
using System.Collections.Generic;
using System.Text;

namespace DeepSpaceKit.Osc
{
    public static class OscCodec
    {
        const int MaxBundleDepth = 8;

        // ------------------------------------------------------------------ reading

        /// <summary>
        /// Parses a UDP datagram (a single OSC message or a bundle, possibly nested) and appends
        /// every message found to <paramref name="output"/>.
        /// Returns false if any part of the packet was malformed (well-formed messages that came
        /// before the problem are still added).
        /// </summary>
        public static bool TryParsePacket(byte[] data, int offset, int length, List<OscMessage> output)
        {
            if (data == null || output == null) return false;
            if (offset < 0 || length < 0 || offset + length > data.Length) return false;
            return ParseElement(data, offset, offset + length, output, 0);
        }

        public static bool TryParsePacket(byte[] data, List<OscMessage> output)
        {
            return data != null && TryParsePacket(data, 0, data.Length, output);
        }

        static bool ParseElement(byte[] d, int start, int end, List<OscMessage> output, int depth)
        {
            if (start >= end) return false; // [Bubble Tea · Yenchun Lin · 2026-01] from Assets/Scripts/OSC Utils/OSCMessage.cs — guard: "if (start >= length) return start;"
            if (d[start] == (byte)'/') return ParseMessage(d, start, end, output);
            if (d[start] == (byte)'#') return ParseBundle(d, start, end, output, depth);
            return false;
        }

        static bool ParseBundle(byte[] d, int start, int end, List<OscMessage> output, int depth)
        {
            if (depth >= MaxBundleDepth) return false;
            if (!TryReadString(d, start, end, out string tag, out int index) || tag != "#bundle") return false;
            if (index + 8 > end) return false;
            index += 8; // OSC time tag (ignored: TUIO trackers send "immediately")

            bool ok = true;
            while (index < end)
            {
                if (index + 4 > end) return false;
                int size = ReadInt32(d, index);
                index += 4;
                // [Bubble Tea · Yenchun Lin · 2026-01] from Assets/Scripts/OSC Utils/OSCMessage.cs — guard: "while (index + 4 <= length)" and
                // "if (messageSize < 0 || messageEnd > length) break;" — kit also rejects sizes not divisible by 4.
                if (size <= 0 || size > end - index || (size & 3) != 0) return false;
                ok &= ParseElement(d, index, index + size, output, depth + 1);
                index += size;
            }
            return ok;
        }

        static bool ParseMessage(byte[] d, int start, int end, List<OscMessage> output)
        {
            if (!TryReadString(d, start, end, out string address, out int index)) return false;

            var message = new OscMessage { Address = address };

            // A message without a type tag string is legal in old OSC implementations: no values.
            if (index >= end)
            {
                output.Add(message);
                return true;
            }

            if (!TryReadString(d, index, end, out string types, out index)) return false;
            if (types.Length == 0 || types[0] != ',') return false;

            for (int t = 1; t < types.Length; t++)
            {
                switch (types[t])
                {
                    case 'i':
                        if (index + 4 > end) return false;
                        message.Values.Add(ReadInt32(d, index));
                        index += 4;
                        break;
                    case 'f':
                        if (index + 4 > end) return false;
                        message.Values.Add(Int32BitsToSingle(ReadInt32(d, index)));
                        index += 4;
                        break;
                    case 's':
                    case 'S':
                        if (!TryReadString(d, index, end, out string s, out index)) return false;
                        message.Values.Add(s);
                        break;
                    case 'b':
                        if (index + 4 > end) return false;
                        int blobSize = ReadInt32(d, index);
                        index += 4;
                        if (blobSize < 0 || blobSize > end - index) return false;
                        var blob = new byte[blobSize];
                        Buffer.BlockCopy(d, index, blob, 0, blobSize);
                        message.Values.Add(blob);
                        index += Pad4(blobSize);
                        if (index > end) return false;
                        break;
                    case 'h':
                    case 't':
                        if (index + 8 > end) return false;
                        message.Values.Add(((long)ReadInt32(d, index) << 32) | (uint)ReadInt32(d, index + 4));
                        index += 8;
                        break;
                    case 'd':
                        if (index + 8 > end) return false;
                        long bits = ((long)ReadInt32(d, index) << 32) | (uint)ReadInt32(d, index + 4);
                        message.Values.Add(BitConverter.Int64BitsToDouble(bits));
                        index += 8;
                        break;
                    case 'c':
                    case 'r':
                    case 'm':
                        if (index + 4 > end) return false;
                        message.Values.Add(ReadInt32(d, index));
                        index += 4;
                        break;
                    case 'T': message.Values.Add(true); break;
                    case 'F': message.Values.Add(false); break;
                    case 'N': message.Values.Add(null); break;
                    case 'I': message.Values.Add(float.PositiveInfinity); break;
                    case '[':
                    case ']':
                        break; // arrays are flattened
                    default:
                        return false; // unknown type: we can't know its size, so stop here
                }
            }

            output.Add(message);
            return true;
        }

        /// <summary>Reads a null-terminated, 4-byte padded OSC string.</summary>
        static bool TryReadString(byte[] d, int start, int end, out string value, out int next)
        {
            value = null;
            next = start;
            int zero = start;
            while (zero < end && d[zero] != 0) zero++;
            if (zero >= end) return false; // no terminator inside the element
            value = Encoding.ASCII.GetString(d, start, zero - start);
            next = start + Pad4(zero - start + 1);
            if (next > end) next = end; // tolerate missing final padding
            return true;
        }

        static int ReadInt32(byte[] d, int i)
        {
            return (d[i] << 24) | (d[i + 1] << 16) | (d[i + 2] << 8) | d[i + 3];
        }

        static float Int32BitsToSingle(int bits)
        {
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }

        static int Pad4(int n)
        {
            return (n + 3) & ~3;
        }

        // ------------------------------------------------------------------ writing

        /// <summary>Encodes a single message. Supported value types: int, float, string, bool, null.</summary>
        public static byte[] EncodeMessage(OscMessage message)
        {
            var buffer = new List<byte>(64);
            WriteMessage(buffer, message);
            return buffer.ToArray();
        }

        /// <summary>Encodes messages as one "#bundle" with an "immediately" time tag.</summary>
        public static byte[] EncodeBundle(IList<OscMessage> messages)
        {
            var buffer = new List<byte>(64 + messages.Count * 64);
            WriteString(buffer, "#bundle");
            WriteInt32(buffer, 0);
            WriteInt32(buffer, 1); // time tag 1 = "immediately"
            var element = new List<byte>(64);
            foreach (OscMessage m in messages)
            {
                element.Clear();
                WriteMessage(element, m);
                WriteInt32(buffer, element.Count);
                buffer.AddRange(element);
            }
            return buffer.ToArray();
        }

        static void WriteMessage(List<byte> buffer, OscMessage message)
        {
            WriteString(buffer, message.Address ?? "/");
            var types = new StringBuilder(",");
            foreach (object v in message.Values)
            {
                switch (v)
                {
                    case int _: types.Append('i'); break;
                    case float _: types.Append('f'); break;
                    case double _: types.Append('f'); break;
                    case string _: types.Append('s'); break;
                    case bool b: types.Append(b ? 'T' : 'F'); break;
                    case null: types.Append('N'); break;
                    default: throw new ArgumentException($"OscCodec cannot encode values of type {v.GetType().Name}");
                }
            }
            WriteString(buffer, types.ToString());
            foreach (object v in message.Values)
            {
                switch (v)
                {
                    case int i: WriteInt32(buffer, i); break;
                    case float f: WriteInt32(buffer, BitConverter.ToInt32(BitConverter.GetBytes(f), 0)); break;
                    case double dd: WriteInt32(buffer, BitConverter.ToInt32(BitConverter.GetBytes((float)dd), 0)); break;
                    case string s: WriteString(buffer, s); break;
                }
            }
        }

        static void WriteString(List<byte> buffer, string s)
        {
            int start = buffer.Count;
            foreach (char c in s) buffer.Add((byte)(c < 128 ? c : '?'));
            buffer.Add(0);
            while (((buffer.Count - start) & 3) != 0) buffer.Add(0);
        }

        static void WriteInt32(List<byte> buffer, int v)
        {
            buffer.Add((byte)(v >> 24));
            buffer.Add((byte)(v >> 16));
            buffer.Add((byte)(v >> 8));
            buffer.Add((byte)v);
        }
    }
}
