using System;
using System.Buffers.Binary;
using System.Text;

namespace PlainBytes.LiteDB
{
    internal static class BufferExtensions
    {
        // https://code.google.com/p/freshbooks-api/source/browse/depend/NClassify.Generator/content/ByteArray.cs?r=bbb6c13ec7a01eae082796550f1ddc05f61694b8
        public static int BinaryCompareTo(this byte[] lh, byte[] rh)
        {
            if (lh == null) return rh == null ? 0 : -1;
            if (rh == null) return 1;

            // lexicographic byte order, shorter array first when one is a prefix of the other
            var result = lh.AsSpan().SequenceCompareTo(rh);

            return result < 0 ? -1 : result > 0 ? 1 : 0;
        }

        /// <summary>
        /// Very fast way to check if all byte array is full of zero
        /// </summary>
        public static bool IsFullZero(this byte[] data) => !data.AsSpan().ContainsAnyExcept((byte)0);

        /// <summary>
        /// Fill all array with defined value
        /// </summary>
        public static byte[] Fill(this byte[] array, byte value, int offset, int count)
        {
            array.AsSpan(offset, count).Fill(value);

            return array;
        }

        /// <summary>
        /// Read UTF8 string until found \0
        /// </summary>
        public static string ReadCString(this byte[] bytes, int startIndex, out int bytesCount)
        {
            var position = Array.IndexOf(bytes, (byte)0x00, startIndex);

            if (position > 0)
            {
                bytesCount = position - startIndex;

                var str = Encoding.UTF8.GetString(bytes, startIndex, bytesCount);

                return str;
            }

            bytesCount = 0;
            return null;
        }

        #region ToBytes helpers (little endian, the datafile byte order)

        public static void ToBytes(this Int16 value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteInt16LittleEndian(array.AsSpan(startIndex), value);

        public static void ToBytes(this Int32 value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteInt32LittleEndian(array.AsSpan(startIndex), value);

        public static void ToBytes(this Int64 value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteInt64LittleEndian(array.AsSpan(startIndex), value);

        public static void ToBytes(this UInt16 value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteUInt16LittleEndian(array.AsSpan(startIndex), value);

        public static void ToBytes(this UInt32 value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteUInt32LittleEndian(array.AsSpan(startIndex), value);

        public static void ToBytes(this UInt64 value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteUInt64LittleEndian(array.AsSpan(startIndex), value);

        public static void ToBytes(this Single value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteSingleLittleEndian(array.AsSpan(startIndex), value);

        public static void ToBytes(this Double value, byte[] array, int startIndex) =>
            BinaryPrimitives.WriteDoubleLittleEndian(array.AsSpan(startIndex), value);

        #endregion
    }
}