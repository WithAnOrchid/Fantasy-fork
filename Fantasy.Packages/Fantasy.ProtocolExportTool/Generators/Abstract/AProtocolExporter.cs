using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fantasy.Network;
using Fantasy.ProtocolExportTool.Generators;
using Fantasy.ProtocolExportTool.Generators.Parsers;
using Fantasy.ProtocolExportTool.Generators.Validators;
using Fantasy.ProtocolExportTool.Models;
using Spectre.Console;

namespace Fantasy.ProtocolExportTool.Abstract;

public abstract partial class AProtocolExporter(
    string protocolDirectory,
    string clientDirectory,
    string serverDirectory,
    OpCodeAllocationSettings opCodeAllocation,
    bool splitOuterMessagesByFile,
    Dictionary<uint, string> sharedUsedCodes,
    ProtocolExportType protocolExportType)
{
    private readonly ConcurrentBag<string> _errors = new();
    private readonly Dictionary<string, int> _routeTypes = new();
    private readonly Dictionary<string, int> _roamingTypes = new();
    
    private readonly HashSet<string> _outerNamespaces = [];
    private readonly HashSet<string> _innerNamespaces = [];

    private readonly Dictionary<string, MessageDefinition> _outerMessages = [];
    private readonly Dictionary<string, MessageDefinition> _innerMessages = [];
    
    private readonly List<EnumDefinition> _outerEnums = [];
    private readonly List<EnumDefinition> _innerEnums = [];
    
    private readonly List<OpcodeInfo> _outerOpcode = [];
    private readonly List<OpcodeInfo> _innerOpcode = [];
    private readonly OpCodeAllocationSettings _opCodeAllocation = opCodeAllocation ?? new OpCodeAllocationSettings();
    private readonly Dictionary<uint, string> _sharedUsedCodes = sharedUsedCodes ?? new Dictionary<uint, string>();
    private string _outerProtocolHash = string.Empty;
    
    protected readonly string ProtocolDirectory = NormalizePath(protocolDirectory);
    protected readonly string ClientDirectory = NormalizeOptionalPath(clientDirectory);
    protected readonly string ServerDirectory = NormalizeOptionalPath(serverDirectory);
    
    private static string NormalizePath(string path)
    {
        return string.IsNullOrWhiteSpace(path) ? throw new ArgumentException("Path cannot be null or empty", nameof(path)) : Path.GetFullPath(path.Trim());
    }

    private static string NormalizeOptionalPath(string path)
    {
        return string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetFullPath(path.Trim());
    }
    
    public bool IsErrors()
    {
        if (_errors.IsEmpty)
        {
            return false;
        }

        AnsiConsole.MarkupLine("[red]The following format errors were found:[/]");
        foreach (var error in _errors)
        {
            AnsiConsole.MarkupLine(error);
        }

        return true;
    }

    #region Generate

    public async Task GenerateRouteTypeAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating RouteType code with {_routeTypes.Count} types...[/]");
                    
        var template = GenerateRouteTypes(_routeTypes);

        if (template == string.Empty)
        {
            return;
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            if (!Directory.Exists(ServerDirectory))
            {
                Directory.CreateDirectory(ServerDirectory);
            }
            
            var filePath = Path.Combine(ServerDirectory, "RouteType.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated RouteType.cs at {filePath}[/]");
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Client))
        {
            if (!Directory.Exists(ClientDirectory))
            {
                Directory.CreateDirectory(ClientDirectory);
            }
            
            var filePath = Path.Combine(ClientDirectory, "RouteType.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated RouteType.cs at {filePath}[/]");
        }
    }

    public async Task GenerateRoamingTypeAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating RoamingType code with {_roamingTypes.Count} types...[/]");
        
        var template = GenerateRoamingTypes(_roamingTypes);
        
        if (template == string.Empty)
        {
            return;
        }
        
        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            if (!Directory.Exists(ServerDirectory))
            {
                Directory.CreateDirectory(ServerDirectory);
            }
            
            var filePath = Path.Combine(ServerDirectory, "RoamingType.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated RoamingType.cs at {filePath}[/]");
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Client))
        {
            if (!Directory.Exists(ClientDirectory))
            {
                Directory.CreateDirectory(ClientDirectory);
            }
            
            var filePath = Path.Combine(ClientDirectory, "RoamingType.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated RoamingType.cs at {filePath}[/]");
        }
    }

    public async Task GenerateOuterOpcodeAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating {_outerOpcode.Count} Outer Opcode...[/]");
        
        var template = GenerateOuterOpcode(_outerOpcode, _outerProtocolHash);
        
        if (template == string.Empty)
        {
            return;
        }
        
        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            if (!Directory.Exists(ServerDirectory))
            {
                Directory.CreateDirectory(ServerDirectory);
            }
            
            var filePath = Path.Combine(ServerDirectory, "OuterOpcode.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated OuterOpcode.cs at {filePath}[/]");
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Client))
        {
            if (!Directory.Exists(ClientDirectory))
            {
                Directory.CreateDirectory(ClientDirectory);
            }
            
            var filePath = Path.Combine(ClientDirectory, "OuterOpcode.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated OuterOpcode.cs at {filePath}[/]");
        }
    }
    
    public async Task GenerateInnerOpcodeAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating {_innerOpcode.Count} Inner Opcode...[/]");
        
        var template = GenerateInnerOpcode(_innerOpcode);
        
        if (template == string.Empty)
        {
            return;
        }
        
        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            if (!Directory.Exists(ServerDirectory))
            {
                Directory.CreateDirectory(ServerDirectory);
            }
            
            var filePath = Path.Combine(ServerDirectory, "InnerOpcode.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated InnerOpcode.cs at {filePath}[/]");
        }
    }

    public async Task GenerateOuterMessageAsync()
    {
        if (_outerMessages.Count == 0)
        {
            return;
        }

        if (!splitOuterMessagesByFile)
        {
            var template = GenerateOuterMessages(_outerNamespaces, _outerMessages, _outerMessages);
            if (template == string.Empty)
            {
                return;
            }

            if (protocolExportType.HasFlag(ProtocolExportType.Server))
            {
                await WriteGeneratedFileAndCleanOuterFilesAsync(ServerDirectory, "OuterMessage.cs", template, keepSingleFile: true);
            }

            if (protocolExportType.HasFlag(ProtocolExportType.Client))
            {
                await WriteGeneratedFileAndCleanOuterFilesAsync(ClientDirectory, "OuterMessage.cs", template, keepSingleFile: true);
            }

            return;
        }

        var modules = _outerMessages.Values
            .GroupBy(message => ResolveOuterModuleName(message.SourceFilePath), StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .ToList();

        var generatedFileNames = new HashSet<string>(StringComparer.Ordinal);
        var renderedModules = new List<(string FileName, string Content)>(modules.Count);

        foreach (var moduleGroup in modules)
        {
            var fileName = $"OuterMessage.{moduleGroup.Key}.cs";
            var moduleMessages = moduleGroup
                .OrderBy(message => message.SourceLineNumber)
                .ThenBy(message => message.Name, StringComparer.Ordinal)
                .ToDictionary(message => message.Name, message => message, StringComparer.Ordinal);
            var template = GenerateOuterMessages(_outerNamespaces, moduleMessages, _outerMessages);
            if (template == string.Empty)
            {
                continue;
            }

            generatedFileNames.Add(fileName);
            renderedModules.Add((fileName, template));
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            await WriteSplitOuterFilesAsync(ServerDirectory, renderedModules, generatedFileNames);
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Client))
        {
            await WriteSplitOuterFilesAsync(ClientDirectory, renderedModules, generatedFileNames);
        }
    }

    private static async Task WriteGeneratedFileAndCleanOuterFilesAsync(
        string targetDirectory,
        string fileName,
        string content,
        bool keepSingleFile)
    {
        if (!Directory.Exists(targetDirectory))
        {
            Directory.CreateDirectory(targetDirectory);
        }

        foreach (var staleFile in Directory.GetFiles(targetDirectory, "OuterMessage.*.cs", SearchOption.TopDirectoryOnly))
        {
            File.Delete(staleFile);
        }

        if (keepSingleFile)
        {
            await File.WriteAllTextAsync(Path.Combine(targetDirectory, fileName), content);
        }
    }

    private static async Task WriteSplitOuterFilesAsync(
        string targetDirectory,
        IReadOnlyList<(string FileName, string Content)> renderedModules,
        IReadOnlySet<string> expectedFileNames)
    {
        if (!Directory.Exists(targetDirectory))
        {
            Directory.CreateDirectory(targetDirectory);
        }

        var monolithicPath = Path.Combine(targetDirectory, "OuterMessage.cs");
        if (File.Exists(monolithicPath))
        {
            File.Delete(monolithicPath);
        }

        foreach (var existingSplit in Directory.GetFiles(targetDirectory, "OuterMessage.*.cs", SearchOption.TopDirectoryOnly))
        {
            var existingName = Path.GetFileName(existingSplit);
            if (!expectedFileNames.Contains(existingName))
            {
                File.Delete(existingSplit);
            }
        }

        foreach (var (fileName, content) in renderedModules)
        {
            await File.WriteAllTextAsync(Path.Combine(targetDirectory, fileName), content);
        }
    }

    private static string ResolveOuterModuleName(string sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath))
        {
            return "Common";
        }

        var moduleName = Path.GetFileNameWithoutExtension(sourceFilePath).Trim();
        return string.IsNullOrEmpty(moduleName) ? "Common" : moduleName;
    }

    public async Task GenerateInnerMessageAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating {_innerMessages.Count} Inner messages...[/]");

        var template = GenerateInnerMessages(_innerNamespaces, _innerMessages);
        
        if (template == string.Empty)
        {
            return;
        }
        
        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            if (!Directory.Exists(ServerDirectory))
            {
                Directory.CreateDirectory(ServerDirectory);
            }

            var filePath = Path.Combine(ServerDirectory, "InnerMessage.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated InnerMessage.cs at {filePath}[/]");
        }
    }

    public async Task GenerateOuterMessageHelperAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating {_outerMessages.Count} Outer messageHelper...[/]");

        var template = GenerateOuterMessageHelper(_outerMessages);

        if (template == string.Empty)
        {
            return;
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Client))
        {
            if (!Directory.Exists(ClientDirectory))
            {
                Directory.CreateDirectory(ClientDirectory);
            }

            var filePath = Path.Combine(ClientDirectory, "NetworkProtocolHelper.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated NetworkProtocolHelper.cs at {filePath}[/]");
        }
    }

    public async Task GenerateOuterEnumsAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating Outer enums...[/]");

        var template = GenerateOuterEnums(_outerEnums);

        if (template == string.Empty)
        {
            return;
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            if (!Directory.Exists(ServerDirectory))
            {
                Directory.CreateDirectory(ServerDirectory);
            }

            var filePath = Path.Combine(ServerDirectory, "OuterEnum.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated OuterEnum.cs at {filePath}[/]");
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Client))
        {
            if (!Directory.Exists(ClientDirectory))
            {
                Directory.CreateDirectory(ClientDirectory);
            }

            var filePath = Path.Combine(ClientDirectory, "OuterEnum.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated OuterEnum.cs at {filePath}[/]");
        }
    }

    public async Task GenerateInnerEnumsAsync()
    {
        // AnsiConsole.MarkupLine($"[cyan]Generating Inner enums...[/]");

        var template = GenerateInnerEnums(_innerEnums);

        if (template == string.Empty)
        {
            return;
        }

        if (protocolExportType.HasFlag(ProtocolExportType.Server))
        {
            if (!Directory.Exists(ServerDirectory))
            {
                Directory.CreateDirectory(ServerDirectory);
            }

            var filePath = Path.Combine(ServerDirectory, "InnerEnum.cs");
            await File.WriteAllTextAsync(filePath, template);
            // AnsiConsole.MarkupLine($"[green]Generated InnerEnum.cs at {filePath}[/]");
        }
    }

    protected abstract string GenerateRouteTypes(IReadOnlyDictionary<string, int> routeTypes);
    protected abstract string GenerateRoamingTypes(IReadOnlyDictionary<string, int> roamingTypes);
    protected abstract string GenerateOuterOpcode(IReadOnlyList<OpcodeInfo> opcodeInfos, string outerProtocolHash);
    protected abstract string GenerateInnerOpcode(IReadOnlyList<OpcodeInfo> opcodeInfos);
    protected abstract string GenerateOuterMessages(
        IReadOnlySet<string> outerNamespaces,
        IReadOnlyDictionary<string, MessageDefinition> messageDefinitions,
        IReadOnlyDictionary<string, MessageDefinition> allKnownMessages);
    protected abstract string GenerateInnerMessages(IReadOnlySet<string> innerNamespaces, IReadOnlyDictionary<string, MessageDefinition> messageDefinitions);
    protected abstract string GenerateOuterMessageHelper(IReadOnlyDictionary<string, MessageDefinition> messageDefinitions);
    protected abstract string GenerateOuterEnums(IReadOnlyList<EnumDefinition> enumDefinitions);
    protected abstract string GenerateInnerEnums(IReadOnlyList<EnumDefinition> enumDefinitions);

    #endregion

    #region ParseRouteType

    public void ParseRouteTypeConfig()
    {
        var configPath = Path.Combine(ProtocolDirectory, "RouteType.Config");

        if (!File.Exists(configPath))
        {
            AnsiConsole.MarkupLine($"[yellow]Warning: RouteType.Config not found at {configPath}[/]");
            return;
        }

        var lines = File.ReadAllLines(configPath);
        
        var regex = MyRegex();

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var lineNumber = i + 1;

            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("//"))
            {
                continue;
            }
            
            var commentIndex = line.IndexOf("//", StringComparison.Ordinal);
            
            if (commentIndex > 0)
            {
                line = line.Substring(0, commentIndex).Trim();
            }

            var match = regex.Match(line);
            if (match.Success)
            {
                var name = match.Groups[1].Value;
                var value = int.Parse(match.Groups[2].Value);

                if (!_routeTypes.TryAdd(name, value))
                {
                    _errors.Add($"[red] RouteType.Config line {lineNumber}: Duplicate route type '{name}'[/]");
                }
            }
            else
            {
                _errors.Add($"[red] RouteType.Config line {lineNumber}: {Markup.Escape(line)}[/]");
            }
        }
    }
    
    public void ParseRoamingTypeConfig()
    {
        var configPath = Path.Combine(ProtocolDirectory, "RoamingType.Config");

        if (!File.Exists(configPath))
        {
            AnsiConsole.MarkupLine($"[yellow]Warning: RoamingType.Config not found at {configPath}[/]");
            return;
        }

        var lines = File.ReadAllLines(configPath);
        var regex = MyRegex();

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var lineNumber = i + 1;

            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("//"))
            {
                continue;
            }
            
            var commentIndex = line.IndexOf("//", StringComparison.Ordinal);
            
            if (commentIndex > 0)
            {
                line = line.Substring(0, commentIndex).Trim();
            }

            var match = regex.Match(line);
            if (match.Success)
            {
                var name = match.Groups[1].Value;
                var value = int.Parse(match.Groups[2].Value);

                if (!_roamingTypes.TryAdd(name, value))
                {
                    _errors.Add($"[red] RoamingType.Config line {lineNumber}: Duplicate roaming type '{name}'[/]");
                }
            }
            else
            {
                _errors.Add($"[red] RoamingType.Config line {lineNumber}: {Markup.Escape(line)}[/]");
            }
        }
    }

    #endregion
    
    #region ParseMessage

    public void ParseAndValidateOuterProtocols()
    {
        ParseAndValidateProtocols("Outer", _outerOpcode, _outerNamespaces, _outerMessages, _outerEnums);
        _outerProtocolHash = ComputeOuterProtocolHash(_outerMessages, _outerEnums);
    }

    public void ParseAndValidateInnerProtocols()
    {
        ParseAndValidateProtocols("Inner", _innerOpcode, _innerNamespaces, _innerMessages, _innerEnums);
    }

    private void ParseAndValidateProtocols(string protocol, List<OpcodeInfo> opcodeInfo, HashSet<string> namespaces, Dictionary<string, MessageDefinition> allMessages, List<EnumDefinition> allEnums)
    {
        var validator = new ProtocolValidator();
        var isOuter = protocol.Equals("Outer", StringComparison.OrdinalIgnoreCase);
        OpCodeGenerator opCodeGenerator;
        try
        {
            opCodeGenerator = new OpCodeGenerator(isOuter, _opCodeAllocation, _sharedUsedCodes);
        }
        catch (InvalidOperationException ex)
        {
            _errors.Add($"[red]{Markup.Escape(ex.Message)}[/]");
            return;
        }

        // 1. 解析所有文件
        foreach (var (filePath, fileLines) in ReadProtocolFilesLinesWithPath(protocol))
        {
            var parser = new ProtocolFileParser(filePath);
            var parseResult = parser.Parse(fileLines);

            // 收集解析错误
            foreach (var error in parser.GetErrors())
            {
                _errors.Add(error);
            }
            
            // 收集Namespaces
            foreach (var @namespace in parseResult.Namespaces)
            {
                namespaces.Add(@namespace);
            }
            
            // 收集Messages
            foreach (var (name, messageDefinition) in parseResult.Messages)
            {
                // 验证消息
                if (!validator.Validate(messageDefinition))
                {
                    continue;
                }
                
                allMessages.Add(name, messageDefinition);
            }

            // 收集Enums
            allEnums.AddRange(parseResult.Enums);
        }

        // 2. 为所有需要 OpCode 的消息生成 OpCode
        foreach (var messageDefinition in allMessages.Values.OrderBy(message => message.Name, StringComparer.Ordinal))
        {
            if (!messageDefinition.HasOpCode)
            {
                continue;
            }

            try
            {
                messageDefinition.OpCode = opCodeGenerator.Generate(messageDefinition);
                opcodeInfo.Add(messageDefinition.OpCode);
            }
            catch (InvalidOperationException ex)
            {
                _errors.Add($"[red]{Markup.Escape(ex.Message)}[/]");
            }
        }
        
        // 3. 验证所有Enum
        foreach (var @enum in allEnums)
        {
            validator.Validate(@enum);
        }

        // 4. 收集验证错误
        foreach (var error in validator.GetErrors())
        {
            _errors.Add(error);
        }
    }

    private static string ComputeOuterProtocolHash(
        IReadOnlyDictionary<string, MessageDefinition> outerMessages,
        IReadOnlyList<EnumDefinition> outerEnums)
    {
        var canonical = new StringBuilder();
        canonical.Append("outer-protocol-v1\n");

        foreach (var message in outerMessages.Values.OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            canonical.Append("M|")
                .Append(message.Name).Append('|')
                .Append(message.InterfaceType).Append('|')
                .Append((message.OpCode?.Code ?? 0).ToString(CultureInfo.InvariantCulture)).Append('|')
                .Append(message.ResponseType ?? string.Empty).Append('|')
                .Append(message.CustomRouteType ?? string.Empty).Append('|')
                .Append(message.ErrorCodeIndex.ToString(CultureInfo.InvariantCulture)).Append('\n');

            foreach (var field in message.Fields
                         .Where(f => f.CustomTextLine == null)
                         .OrderBy(f => f.KeyIndex))
            {
                canonical.Append("F|")
                    .Append(field.KeyIndex.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(field.Name).Append('|')
                    .Append(field.CollectionType).Append('|')
                    .Append(field.Type).Append('|')
                    .Append(field.MapKeyType).Append('|')
                    .Append(field.MapValueType).Append('\n');
            }
        }

        foreach (var @enum in outerEnums.OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            canonical.Append("E|").Append(@enum.Name).Append('\n');
            foreach (var value in @enum.Values
                         .OrderBy(v => v.Value)
                         .ThenBy(v => v.Name, StringComparer.Ordinal))
            {
                canonical.Append("V|")
                    .Append(value.Name).Append('|')
                    .Append(value.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString()));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }
    
    private IEnumerable<(string FilePath, string[] Lines)> ReadProtocolFilesLinesWithPath(string protocolDir)
    {
        var protocolPath = Path.Combine(ProtocolDirectory, protocolDir);

        if (!Directory.Exists(protocolPath))
        {
            AnsiConsole.MarkupLine($"[yellow]Warning: {protocolDir} directory not found at {protocolPath}[/]");
            yield break;
        }

        var files = Directory.GetFiles(protocolPath, "*.proto", SearchOption.AllDirectories)
            .OrderBy(f => Path.GetRelativePath(protocolPath, f), StringComparer.Ordinal);

        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            yield return (file, lines);
        }
    }

    #endregion
    
    [GeneratedRegex(@"^\s*(\w+)\s*=\s*(\d+)\s*$", RegexOptions.Compiled)]
    private static partial Regex MyRegex();
}
