using FactoryMonitor.Communication.Addressing;
using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;

namespace FactoryMonitor.Communication.Polling;

public sealed record PlannedTag(PlcTag Tag, int Index, int Count);

public sealed record ReadBlock(ModbusArea Area, int Offset, int Count, IReadOnlyList<PlannedTag> Tags);

/// <summary>Yakın adresleri tek istekte birleştirir; haberleşme trafiğini azaltır.</summary>
public static class ReadPlan
{
    public const int MaxRegisters = 100, MaxRegisterGap = 16, MaxBits = 256, MaxBitGap = 64;

    public static (IReadOnlyList<ReadBlock> Blocks, IReadOnlyList<PlcTag> Invalid) Create(PlcFamily family, IEnumerable<PlcTag> tags)
    {
        var invalid = new List<PlcTag>();
        var items = new List<(ModbusAddress Address, int Count, PlcTag Tag)>();
        foreach (var tag in tags)
        {
            // Bit adresi yalnızca Bool olabilir; register'dan Bool okumaya izin verilir.
            if (ModbusAddress.TryParse(family, tag.Address, out var a) && (!a.IsBit || tag.DataType == TagDataType.Bool)
                && a.Offset + tag.RegisterCount <= 65536)
                items.Add((a, a.IsBit ? 1 : tag.RegisterCount, tag));
            else invalid.Add(tag);
        }

        var blocks = new List<ReadBlock>();
        foreach (var area in items.GroupBy(i => i.Address.Area))
        {
            var (max, gap) = area.First().Address.IsBit ? (MaxBits, MaxBitGap) : (MaxRegisters, MaxRegisterGap);
            var members = new List<PlannedTag>();
            int start = 0, end = 0;
            foreach (var (address, count, tag) in area.OrderBy(i => i.Address.Offset))
            {
                var newEnd = Math.Max(end, address.Offset + count);
                if (members.Count > 0 && (address.Offset - end > gap || newEnd - start > max))
                {
                    blocks.Add(new ReadBlock(area.Key, start, end - start, members));
                    members = [];
                }
                if (members.Count == 0) (start, newEnd) = (address.Offset, address.Offset + count);
                end = newEnd;
                members.Add(new PlannedTag(tag, address.Offset - start, count));
            }
            blocks.Add(new ReadBlock(area.Key, start, end - start, members));
        }
        return (blocks, invalid);
    }
}
