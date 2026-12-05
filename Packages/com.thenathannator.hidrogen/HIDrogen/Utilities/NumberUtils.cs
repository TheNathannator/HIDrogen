using System.Globalization;

namespace HIDrogen.Utilities
{
    internal static class NumberUtils
    {
        #region Integer parsing

        public static sbyte ParseIntegerI8(string str, sbyte defaultValue = 0)
        {
            return TryParseIntegerI8(str, out sbyte value) ? value : defaultValue;
        }

        public static short ParseIntegerI16(string str, short defaultValue = 0)
        {
            return TryParseIntegerI16(str, out short value) ? value : defaultValue;
        }

        public static int ParseIntegerI32(string str, int defaultValue = 0)
        {
            return TryParseIntegerI32(str, out int value) ? value : defaultValue;
        }

        public static long ParseIntegerI64(string str, long defaultValue = 0)
        {
            return TryParseIntegerI64(str, out long value) ? value : defaultValue;
        }

        public static byte ParseIntegerU8(string str, byte defaultValue = 0)
        {
            return TryParseIntegerU8(str, out byte value) ? value : defaultValue;
        }

        public static ushort ParseIntegerU16(string str, ushort defaultValue = 0)
        {
            return TryParseIntegerU16(str, out ushort value) ? value : defaultValue;
        }

        public static uint ParseIntegerU32(string str, uint defaultValue = 0)
        {
            return TryParseIntegerU32(str, out uint value) ? value : defaultValue;
        }

        public static ulong ParseIntegerU64(string str, ulong defaultValue = 0)
        {
            return TryParseIntegerU64(str, out ulong value) ? value : defaultValue;
        }

        // --------------------

        public static bool TryParseIntegerI8(string str, out sbyte value)
        {
            return sbyte.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseIntegerI16(string str, out short value)
        {
            return short.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseIntegerI32(string str, out int value)
        {
            return int.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseIntegerI64(string str, out long value)
        {
            return long.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseIntegerU8(string str, out byte value)
        {
            return byte.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseIntegerU16(string str, out ushort value)
        {
            return ushort.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseIntegerU32(string str, out uint value)
        {
            return uint.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseIntegerU64(string str, out ulong value)
        {
            return ulong.TryParse(str, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        #endregion

        #region Hex parsing

        public static sbyte ParseHexI8(string str, sbyte defaultValue = 0)
        {
            return TryParseHexI8(str, out sbyte value) ? value : defaultValue;
        }

        public static short ParseHexI16(string str, short defaultValue = 0)
        {
            return TryParseHexI16(str, out short value) ? value : defaultValue;
        }

        public static int ParseHexI32(string str, int defaultValue = 0)
        {
            return TryParseHexI32(str, out int value) ? value : defaultValue;
        }

        public static long ParseHexI64(string str, long defaultValue = 0)
        {
            return TryParseHexI64(str, out long value) ? value : defaultValue;
        }

        public static byte ParseHexU8(string str, byte defaultValue = 0)
        {
            return TryParseHexU8(str, out byte value) ? value : defaultValue;
        }

        public static ushort ParseHexU16(string str, ushort defaultValue = 0)
        {
            return TryParseHexU16(str, out ushort value) ? value : defaultValue;
        }

        public static uint ParseHexU32(string str, uint defaultValue = 0)
        {
            return TryParseHexU32(str, out uint value) ? value : defaultValue;
        }

        public static ulong ParseHexU64(string str, ulong defaultValue = 0)
        {
            return TryParseHexU64(str, out ulong value) ? value : defaultValue;
        }

        // --------------------

        private static string TrimHexPrefix(string str)
        {
            // Hex prefix is not accepted by parsing
            if (str != null && str.StartsWith("0x"))
            {
                return str.Substring("0x".Length);
            }

            return str;
        }

        public static bool TryParseHexI8(string str, out sbyte value)
        {
            str = TrimHexPrefix(str);
            return sbyte.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseHexI16(string str, out short value)
        {
            str = TrimHexPrefix(str);
            return short.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseHexI32(string str, out int value)
        {
            str = TrimHexPrefix(str);
            return int.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseHexI64(string str, out long value)
        {
            str = TrimHexPrefix(str);
            return long.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseHexU8(string str, out byte value)
        {
            str = TrimHexPrefix(str);
            return byte.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseHexU16(string str, out ushort value)
        {
            str = TrimHexPrefix(str);
            return ushort.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseHexU32(string str, out uint value)
        {
            str = TrimHexPrefix(str);
            return uint.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        public static bool TryParseHexU64(string str, out ulong value)
        {
            str = TrimHexPrefix(str);
            return ulong.TryParse(str, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        #endregion

        #region Value alignment

        // Copied from UnityEngine.InputSystem.Utilities
        public static int AlignToMultiple(int number, int alignment)
        {
            var remainder = number % alignment;
            if (remainder == 0)
                return number;

            return number + alignment - remainder;
        }

        // Copied from UnityEngine.InputSystem.Utilities
        public static long AlignToMultiple(long number, long alignment)
        {
            var remainder = number % alignment;
            if (remainder == 0)
                return number;

            return number + alignment - remainder;
        }

        // Copied from UnityEngine.InputSystem.Utilities
        public static uint AlignToMultiple(uint number, uint alignment)
        {
            var remainder = number % alignment;
            if (remainder == 0)
                return number;

            return number + alignment - remainder;
        }

        #endregion
    }
}