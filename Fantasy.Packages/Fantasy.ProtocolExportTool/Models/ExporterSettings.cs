using System.Collections.Generic;

namespace Fantasy.ProtocolExportTool.Models;

public class ExporterSettings
{
    public ExportSettings Export { get; set; } = new();
}

public class ExportSettings
{
    public SettingItem NetworkProtocolDirectory { get; set; } = new();
    public SettingItem NetworkProtocolServerDirectory { get; set; } = new();
    public SettingItem NetworkProtocolClientDirectory { get; set; } = new();
    public SettingItem SharedOpCodeCacheFile { get; set; } = new();
    public ProtocolExportType ExportType { get; set; } = ProtocolExportType.All;
    public bool SplitOuterMessagesByFile { get; set; } = true;
    public OpCodeAllocationSettings OpCodeAllocation { get; set; } = new();
    public List<PackageExportSettings> PackageExports { get; set; } = new();
}

public class OpCodeAllocationSettings
{
    public uint DefaultStartIndex { get; set; } = 10001;
    public uint DefaultEndIndex { get; set; } = 8388606;
    public List<OpCodeDomainRangeSettings> Domains { get; set; } = new();
    public Dictionary<string, uint> PinnedIndices { get; set; } = new();
}

public class OpCodeDomainRangeSettings
{
    public string Domain { get; set; } = string.Empty;
    public uint StartIndex { get; set; }
    public uint EndIndex { get; set; }
}

public class PackageExportSettings
{
    public SettingItem NetworkProtocolDirectory { get; set; } = new();
    public SettingItem NetworkProtocolServerDirectory { get; set; } = new();
    public SettingItem NetworkProtocolClientDirectory { get; set; } = new();
    public ProtocolExportType ExportType { get; set; } = ProtocolExportType.All;
}

public class SettingItem
{
    public string Value { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
}
