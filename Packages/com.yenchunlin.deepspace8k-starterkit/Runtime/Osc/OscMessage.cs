// Deep Space 8K Unity Starter Kit
// OSC message data structure.
//
// OSC (Open Sound Control) is the transport used by TUIO, the protocol the Deep Space
// tracking system speaks. An OSC message is an address ("/tuio/2Dcur") plus a list of
// typed values (strings, ints, floats).

using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DeepSpaceKit.Osc
{
    /// <summary>One OSC message: an address and a list of values (int, float, string, ...).</summary>
    public sealed class OscMessage
    {
        /// <summary>OSC address, for example "/tuio/2Dcur".</summary>
        public string Address;

        /// <summary>Values in the order they appeared. Types: int, float, string, long, double, bool, byte[] or null.</summary>
        public readonly List<object> Values = new List<object>(8);

        public OscMessage() { }

        public OscMessage(string address, params object[] values)
        {
            Address = address;
            if (values != null) Values.AddRange(values);
        }

        public int Count => Values.Count;

        /// <summary>Value at index as a string, or null when missing or not a string.</summary>
        public string GetString(int index)
        {
            return index >= 0 && index < Values.Count ? Values[index] as string : null;
        }

        /// <summary>Tries to read an int. Floats are truncated. Returns false when missing or not numeric.</summary>
        public bool TryGetInt(int index, out int value)
        {
            value = 0;
            if (index < 0 || index >= Values.Count) return false;
            switch (Values[index])
            {
                case int i: value = i; return true;
                case long l: value = (int)l; return true;
                case float f when !float.IsNaN(f) && !float.IsInfinity(f): value = (int)f; return true;
                case double d when !double.IsNaN(d) && !double.IsInfinity(d): value = (int)d; return true;
                default: return false;
            }
        }

        /// <summary>Tries to read a finite float. Ints are converted. Returns false when missing, not numeric, NaN or infinite.</summary>
        public bool TryGetFloat(int index, out float value)
        {
            value = 0f;
            if (index < 0 || index >= Values.Count) return false;
            switch (Values[index])
            {
                case float f: value = f; break;
                case int i: value = i; break;
                case double d: value = (float)d; break;
                case long l: value = l; break;
                default: return false;
            }
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>Float at index, or <paramref name="fallback"/> when it cannot be read.</summary>
        public float GetFloat(int index, float fallback = 0f)
        {
            return TryGetFloat(index, out float v) ? v : fallback;
        }

        public override string ToString()
        {
            var sb = new StringBuilder(Address ?? "(null)");
            foreach (object o in Values)
            {
                sb.Append(' ');
                if (o is float f) sb.Append(f.ToString("0.###", CultureInfo.InvariantCulture));
                else sb.Append(o == null ? "nil" : o.ToString());
            }
            return sb.ToString();
        }
    }
}
