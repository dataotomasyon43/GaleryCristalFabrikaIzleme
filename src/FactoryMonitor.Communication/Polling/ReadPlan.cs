using FactoryMonitor.Core.Entities;
using FactoryMonitor.Core.Enums;
using FactoryMonitor.Core.Plc;

namespace FactoryMonitor.Communication.Polling;

public sealed record PlannedTag(PlcTag Tag, PlcAddress Address, int Index, int Count)
{
    public double Decode(ushort[] block) => RegisterDecoder.Decode(Address.Extract(block.AsSpan(Index, Count)), Tag);
}

public sealed record ReadBlock(PlcRange Range, IReadOnlyList<PlannedTag> Tags)
{
    /// <summary>Blok reddedilince sorunlu adresi bulmak için her tag ayrı istenir.</summary>
    public IEnumerable<ReadBlock> Split() => Tags.Select(t =>
        new ReadBlock(Range with { Offset = Range.Offset + t.Index, Count = t.Count }, [t with { Index = 0 }]));
}

/// <summary>Yakın adresleri tek istekte birleştirir; haberleşme trafiğini azaltır.</summary>
public static class ReadPlan
{
    public const int MaxRegisters = 100, MaxRegisterGap = 16, MaxBits = 256, MaxBitGap = 64, MaxBytes = 200, MaxByteGap = 32;

    public static (IReadOnlyList<ReadBlock> Blocks, IReadOnlyList<PlcTag> Invalid) Create(PlcFamily family, IEnumerable<PlcTag> tags)
    {
        var invalid = new List<PlcTag>();
        var items = new List<(PlcAddress Address, PlcRange Range, PlcTag Tag)>();
        foreach (var tag in tags)
        {
            if (PlcAddress.TryParse(family, tag.Address, out var a) && a.TypeError(tag.DataType) is null
                && a.Range(tag.RegisterCount) is var range && range.Offset + range.Count <= 65536)
                items.Add((a, range, tag));
            else invalid.Add(tag);
        }

        var blocks = new List<ReadBlock>();
        foreach (var area in items.GroupBy(i => (i.Range.Area, i.Range.Db)))
        {
            var (max, gap) = area.Key.Area.IsS7() ? (MaxBytes, MaxByteGap)
                : area.First().Address.IsBit ? (MaxBits, MaxBitGap) : (MaxRegisters, MaxRegisterGap);
            var members = new List<PlannedTag>();
            int start = 0, end = 0;
            foreach (var (address, range, tag) in area.OrderBy(i => i.Range.Offset))
            {
                var newEnd = Math.Max(end, range.Offset + range.Count);
                if (members.Count > 0 && (range.Offset - end > gap || newEnd - start > max))
                {
                    Close();
                    members = [];
                }
                if (members.Count == 0) (start, newEnd) = (range.Offset, range.Offset + range.Count);
                end = newEnd;
                members.Add(new PlannedTag(tag, address, range.Offset - start, range.Count));
            }
            Close();

            void Close() => blocks.Add(new ReadBlock(new PlcRange(area.Key.Area, start, end - start, area.Key.Db), members));
        }
        return (blocks, invalid);
    }
}
