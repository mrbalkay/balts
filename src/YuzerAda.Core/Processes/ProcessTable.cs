using System.Buffers.Binary;
using System.Text;
using YuzerAda.Core.Display;

namespace YuzerAda.Core.Processes;

/// <param name="Started">Windows'un verdiği başlangıç damgası; numara başka bir programa geçtiyse değişir.</param>
/// <param name="Memory">Yalnızca bu sürecin kullandığı bellek (Görev Yöneticisi'ndeki değer), bayt.</param>
public sealed record ProcessSample(int Id, string Name, long Started, TimeSpan Cpu, long Memory);

/// <summary>Aynı programın bütün süreçleri. Cpu: bilgisayarın tamamına oranı, 0..1.</summary>
public sealed record ProcessGroup(string Name, double Cpu, long Memory, IReadOnlyList<ProcessSample> Members);

/// <summary>Windows'un süreç tablosunu okur, programlara göre toplar.</summary>
public static class ProcessTable
{
    // SYSTEM_PROCESS_INFORMATION, 64 bit yerleşimi.
    private const int EntrySize = 0x68;
    private const int PrivateMemory = 0x08;
    private const int CreateTime = 0x20;
    private const int UserTime = 0x28;
    private const int KernelTime = 0x30;
    private const int NameLength = 0x38;
    private const int NamePointer = 0x40;
    private const int ProcessId = 0x50;

    /// <summary>Sonlandırılınca Windows'u kapatan, oturumu düşüren ya da masaüstünü götüren süreçler.</summary>
    private static readonly HashSet<string> Critical = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Registry", "Memory Compression", "Secure System", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "LsaIso",
        "svchost", "dwm", "fontdrvhost", "sihost", "explorer", "YuzerAda",
    };

    public static bool CanEnd(string name) => !Critical.Contains(name);

    /// <param name="buffer">NtQuerySystemInformation'ın doldurduğu alan.</param>
    /// <param name="address">Alanın bellekteki yeri; adlar alanın içine işaret eder.</param>
    public static IReadOnlyList<ProcessSample> Parse(ReadOnlySpan<byte> buffer, long address)
    {
        List<ProcessSample> result = [];
        for (var at = 0; at >= 0 && at + EntrySize <= buffer.Length;)
        {
            var entry = buffer[at..];
            var id = BinaryPrimitives.ReadInt64LittleEndian(entry[ProcessId..]);
            if (id != 0) // 0: boşta geçen süre.
            {
                var length = BinaryPrimitives.ReadUInt16LittleEndian(entry[NameLength..]);
                var start = BinaryPrimitives.ReadInt64LittleEndian(entry[NamePointer..]) - address;
                var name = length > 0 && start >= 0 && start + length <= buffer.Length ? Encoding.Unicode.GetString(buffer.Slice((int)start, length)) : "";
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
                result.Add(new((int)id, name.Length > 0 ? name : $"Süreç {id}", BinaryPrimitives.ReadInt64LittleEndian(entry[CreateTime..]),
                    TimeSpan.FromTicks(BinaryPrimitives.ReadInt64LittleEndian(entry[UserTime..]) + BinaryPrimitives.ReadInt64LittleEndian(entry[KernelTime..])),
                    BinaryPrimitives.ReadInt64LittleEndian(entry[PrivateMemory..])));
            }
            var next = BinaryPrimitives.ReadUInt32LittleEndian(entry);
            if (next == 0 || next > int.MaxValue - at) break;
            at += (int)next;
        }
        return result;
    }

    /// <summary>İşlemci payı iki okuma arasındaki farktır; ilk okumada ve yeni başlayan süreçte sıfırdır.</summary>
    public static IReadOnlyList<ProcessGroup> Group(IReadOnlyList<ProcessSample> before, IReadOnlyList<ProcessSample> now, TimeSpan elapsed, int processors)
    {
        var earlier = before.ToDictionary(p => (p.Id, p.Started), p => p.Cpu);
        var capacity = elapsed.TotalSeconds * Math.Max(1, processors);
        double Share(ProcessSample p) => capacity > 0 && earlier.TryGetValue((p.Id, p.Started), out var cpu) ? Math.Max(0, (p.Cpu - cpu).TotalSeconds / capacity) : 0;
        return [.. now.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProcessGroup(g.First().Name, Math.Min(1, g.Sum(Share)), g.Sum(p => p.Memory), [.. g]))];
    }

    public static IReadOnlyList<ProcessGroup> Top(IEnumerable<ProcessGroup> groups, bool byMemory, int count) =>
        [.. (byMemory ? groups.OrderByDescending(g => g.Memory) : groups.OrderByDescending(g => Math.Round(g.Cpu, 3)).ThenByDescending(g => g.Memory))
            .ThenBy(g => g.Name, StringComparer.OrdinalIgnoreCase).Take(count)];

    public static string MemoryText(long bytes)
    {
        var mb = bytes / 1024.0 / 1024;
        return mb < 1000 ? string.Create(Format.Turkish, $"{mb:0} MB") : string.Create(Format.Turkish, $"{mb / 1024:0.0} GB");
    }

    public static string CpuText(double share) => string.Create(Format.Turkish, $"%{share * 100:0.0}");
}
