using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Core.Plc;

public static class RegisterDecoder
{
    /// <summary>Ham word'leri mühendislik değerine çevirir: ham × ölçek + offset.</summary>
    public static double Decode(ReadOnlySpan<ushort> words, PlcTag tag) =>
        Raw(words, tag.DataType, tag.WordOrder, tag.ByteOrder) * tag.Scale + tag.Offset;

    public static double Raw(ReadOnlySpan<ushort> words, TagDataType type, WordOrder wordOrder, ByteOrder byteOrder)
    {
        ulong bits = 0;
        for (var i = 0; i < words.Length; i++)
        {
            var word = words[wordOrder == WordOrder.HighWordFirst ? i : words.Length - 1 - i];
            if (byteOrder == ByteOrder.LittleEndian) word = (ushort)(word << 8 | word >> 8);
            bits = bits << 16 | word;
        }
        return type switch
        {
            TagDataType.Bool => bits != 0 ? 1 : 0,
            TagDataType.UInt8 => (byte)bits,
            TagDataType.Int16 => (short)bits,
            TagDataType.UInt16 => (ushort)bits,
            TagDataType.Int32 => (int)bits,
            TagDataType.UInt32 => (uint)bits,
            TagDataType.Int64 => (long)bits,
            TagDataType.Float32 => BitConverter.UInt32BitsToSingle((uint)bits),
            TagDataType.Float64 => BitConverter.UInt64BitsToDouble(bits),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
    }
}
