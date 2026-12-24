using System.Runtime.InteropServices;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>
/// What Windows itself knows about graphics cards: whether a card sits inside the processor, its
/// temperature and its clock. Works for all makers without a driver of our own.
/// </summary>
public sealed unsafe class GraphicsKernel : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct AdapterInfo { public uint Handle, LuidLow; public int LuidHigh; public uint Sources; public int Precise; }
    [StructLayout(LayoutKind.Sequential)] private struct Adapters { public uint Count; public AdapterInfo* List; }
    [StructLayout(LayoutKind.Sequential)] private struct Query { public uint Handle; public int Type; public void* Data; public uint Size; }
    [StructLayout(LayoutKind.Sequential)] private struct Performance { public uint Physical; public ulong MemoryClock, MaxMemoryClock, MaxMemoryClockOc, MemoryBandwidth, BusBandwidth; public uint Fan, Power, Temperature; public byte Override; }
    [StructLayout(LayoutKind.Sequential)] private struct Node { public uint Ordinal, Physical; public ulong Clock, MaxClock, MaxClockOc; public uint Voltage, MaxVoltage, MaxVoltageOc; public ulong Latency; public ulong Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct Description { public fixed char Name[128]; public uint Vendor, Device, SubSystem, Revision; public nuint Video, System, Shared; public uint LuidLow; public int LuidHigh; public uint Flags; }

    [DllImport("gdi32.dll")] private static extern int D3DKMTEnumAdapters2(Adapters* adapters);
    [DllImport("gdi32.dll")] private static extern int D3DKMTQueryAdapterInfo(Query* query);
    [DllImport("gdi32.dll")] private static extern int D3DKMTCloseAdapter(uint* handle);
    [DllImport("dxgi.dll")] private static extern int CreateDXGIFactory1(Guid* id, nint* factory);
    [DllImport("d3d11.dll")] private static extern int D3D11CreateDevice(nint adapter, int driver, nint software, uint flags, int* levels, uint count, uint sdk, nint* device, int* level, nint* context);

    /// <param name="Maker">PCI number of the maker.</param>
    public sealed record Card(string Name, GpuKind Kind, uint Maker);

    private readonly List<(uint Handle, string Name)> adapters = [];
    private readonly Dictionary<uint, uint> nodeSizes = [];

    public IReadOnlyList<Card> Cards { get; }

    public GraphicsKernel()
    {
        Cards = ReadKinds(out Dictionary<long, string> names);
        AdapterInfo* list = stackalloc AdapterInfo[32];
        var all = new Adapters { Count = 32, List = list };
        if (D3DKMTEnumAdapters2(&all) != 0) return;
        for (int i = 0; i < all.Count; i++)
        {
            uint handle = list[i].Handle;
            if (names.TryGetValue(Luid(list[i].LuidLow, list[i].LuidHigh), out string? name)) adapters.Add((handle, name));
            else _ = D3DKMTCloseAdapter(&handle);
        }
    }

    private static long Luid(uint low, int high) => (long)high << 32 | low;
    private static nint Slot(nint self, int index) => (*(nint**)self)[index];
    private static void Release(nint self) { if (self != 0) ((delegate* unmanaged<nint, uint>)Slot(self, 2))(self); }

    private static List<Card> ReadKinds(out Dictionary<long, string> names)
    {
        names = [];
        var cards = new List<Card>();
        Guid id = new("770aae78-f26f-4dba-a829-253c83d1b387");
        nint factory = 0;
        if (CreateDXGIFactory1(&id, &factory) < 0 || factory == 0) return cards;
        for (uint i = 0; i < 16; i++)
        {
            nint adapter = 0;
            // IDXGIFactory1.EnumAdapters1, IDXGIAdapter1.GetDesc1
            if (((delegate* unmanaged<nint, uint, nint*, int>)Slot(factory, 12))(factory, i, &adapter) < 0) break;
            Description d;
            bool described = ((delegate* unmanaged<nint, Description*, int>)Slot(adapter, 10))(adapter, &d) >= 0;
            const uint SoftwareCard = 2;
            if (described && (d.Flags & SoftwareCard) == 0 && names.TryAdd(Luid(d.LuidLow, d.LuidHigh), new string(d.Name)))
                cards.Add(new Card(new string(d.Name), KindOf(adapter), d.Vendor));
            Release(adapter);
        }
        Release(factory);
        return cards;
    }

    /// <summary>Graphics inside the processor works directly in the memory of the PC.</summary>
    private static GpuKind KindOf(nint adapter)
    {
        nint device = 0;
        if (D3D11CreateDevice(adapter, 0, 0, 0, null, 0, 7, &device, null, null) < 0 || device == 0) return GpuKind.Unknown;
        // ID3D11Device.CheckFeatureSupport with D3D11_FEATURE_DATA_D3D11_OPTIONS2; its last field is UnifiedMemoryArchitecture.
        int* options = stackalloc int[8];
        int result = ((delegate* unmanaged<nint, int, void*, uint, int>)Slot(device, 33))(device, 14, options, 32);
        Release(device);
        return result < 0 ? GpuKind.Unknown : options[7] != 0 ? GpuKind.Integrated : GpuKind.Separate;
    }

    /// <summary>Temperature and clock; null what the graphics driver does not tell Windows.</summary>
    public (double? Temperature, double? ClockMhz) Read(string name)
    {
        // Two cards of one model cannot be told apart here.
        if (adapters.Count(a => a.Name == name) != 1) return default;
        uint handle = adapters.First(a => a.Name == name).Handle;
        var p = new Performance();
        var q = new Query { Handle = handle, Type = 62, Data = &p, Size = (uint)sizeof(Performance) };
        double? temperature = D3DKMTQueryAdapterInfo(&q) == 0 && p.Temperature is > 0 and < 1500 ? p.Temperature / 10.0 : null;
        // The size of this structure differs between Windows versions.
        foreach (uint size in nodeSizes.TryGetValue(handle, out uint known) ? (uint[])[known] : [64, 56, 60])
        {
            var n = new Node();
            q = new Query { Handle = handle, Type = 61, Data = &n, Size = size };
            if (D3DKMTQueryAdapterInfo(&q) != 0) continue;
            nodeSizes[handle] = size;
            return (temperature, n.Clock > 0 ? n.Clock / 1e6 : null);
        }
        nodeSizes[handle] = 64;
        return (temperature, null);
    }

    public void Dispose()
    {
        foreach ((uint open, _) in adapters) { uint handle = open; _ = D3DKMTCloseAdapter(&handle); }
        adapters.Clear();
    }
}
