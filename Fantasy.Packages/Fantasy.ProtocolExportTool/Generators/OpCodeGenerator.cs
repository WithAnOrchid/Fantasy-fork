using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Fantasy.Network;
using Fantasy.ProtocolExportTool.Models;

namespace Fantasy.ProtocolExportTool.Generators;

/// <summary>
/// 确定性 OpCode 生成器：按配置的域号段对消息名哈希或使用显式固定索引，彻底消除增量缓存与撞号顺延。
/// </summary>
public sealed class OpCodeGenerator
{
    public const uint MinUserIndex = 10001;
    public const uint MaxUserIndex = 8388606; // 0x7FFFFE，保留 0x7FFFFF (8388607) 给基准测试

    private readonly bool _isOuter;
    private readonly OpCodeAllocationSettings _allocation;
    private readonly Dictionary<string, OpCodeDomainRangeSettings> _domainsByName = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<uint, string> _usedCodeOwners;
    private readonly Dictionary<string, uint> _assignedCodes = new(StringComparer.Ordinal);

    public OpCodeGenerator(bool isOuter)
        : this(isOuter, new OpCodeAllocationSettings(), new Dictionary<uint, string>())
    {
    }

    public OpCodeGenerator(
        bool isOuter,
        OpCodeAllocationSettings? allocation,
        Dictionary<uint, string>? sharedCodeOwners = null)
    {
        _isOuter = isOuter;
        _allocation = allocation ?? new OpCodeAllocationSettings();
        _usedCodeOwners = sharedCodeOwners ?? new Dictionary<uint, string>();
        ValidateAllocation(_allocation);
    }

    public IReadOnlyDictionary<string, uint> AssignedCodes => _assignedCodes;

    public OpcodeInfo Generate(MessageDefinition message)
    {
        var protocolType = GetProtocolType(message.InterfaceType);
        var index = AllocateIndex(message);
        var code = OpCode.Create(message.Protocol.OpCodeType, protocolType, index);

        if (!_usedCodeOwners.TryAdd(code, message.Name))
        {
            var existingOwner = _usedCodeOwners[code];
            throw new InvalidOperationException(
                $"OpCode 冲突：{code}（Protocol={protocolType}, Index={index}）同时被消息 '{existingOwner}' 与 '{message.Name}' 命中。请重命名消息或调整域号段配置，禁止顺延。");
        }

        _assignedCodes[message.Name] = code;
        return new OpcodeInfo
        {
            Name = message.Name,
            ProtocolType = message.Protocol.OpCodeType,
            Code = code
        };
    }

    private void ValidateAllocation(OpCodeAllocationSettings allocation)
    {
        ValidateRange("Default", allocation.DefaultStartIndex, allocation.DefaultEndIndex);

        var domains = new List<OpCodeDomainRangeSettings>(allocation.Domains.Count);
        foreach (var range in allocation.Domains)
        {
            if (string.IsNullOrWhiteSpace(range.Domain))
            {
                throw new InvalidOperationException("OpCodeAllocation.Domains 存在空的 Domain 名称。");
            }

            ValidateRange(range.Domain, range.StartIndex, range.EndIndex);
            if (!_domainsByName.TryAdd(range.Domain.Trim(), range))
            {
                throw new InvalidOperationException($"OpCodeAllocation.Domains 存在重复域 '{range.Domain}'。");
            }

            foreach (var existing in domains)
            {
                var overlaps = range.StartIndex <= existing.EndIndex && existing.StartIndex <= range.EndIndex;
                if (overlaps)
                {
                    throw new InvalidOperationException(
                        $"OpCode 域号段重叠：'{existing.Domain}' ({existing.StartIndex}..{existing.EndIndex}) 与 '{range.Domain}' ({range.StartIndex}..{range.EndIndex})。");
                }
            }

            domains.Add(range);
        }

        foreach (var (messageName, pinnedIndex) in allocation.PinnedIndices)
        {
            if (string.IsNullOrWhiteSpace(messageName))
            {
                throw new InvalidOperationException("OpCodeAllocation.PinnedIndices 存在空的消息名。");
            }

            if (pinnedIndex is < MinUserIndex or > MaxUserIndex)
            {
                throw new InvalidOperationException(
                    $"固定 OpCode 索引 '{messageName}'={pinnedIndex} 超出允许范围 [{MinUserIndex}, {MaxUserIndex}]。");
            }
        }
    }

    private static void ValidateRange(string label, uint startIndex, uint endIndex)
    {
        if (startIndex < MinUserIndex || endIndex > MaxUserIndex || startIndex > endIndex)
        {
            throw new InvalidOperationException(
                $"OpCode 号段 '{label}' 范围 [{startIndex}, {endIndex}] 无效，必须位于 [{MinUserIndex}, {MaxUserIndex}] 且 Start <= End。");
        }
    }

    private uint AllocateIndex(MessageDefinition message)
    {
        if (_allocation.PinnedIndices.TryGetValue(message.Name, out var pinnedIndex))
        {
            return pinnedIndex;
        }

        var domain = ResolveDomainName(message.SourceFilePath);
        uint startIndex;
        uint endIndex;
        if (!string.IsNullOrEmpty(domain) && _domainsByName.TryGetValue(domain, out var range))
        {
            startIndex = range.StartIndex;
            endIndex = range.EndIndex;
        }
        else
        {
            startIndex = _allocation.DefaultStartIndex;
            endIndex = _allocation.DefaultEndIndex;
        }

        var span = (ulong)(endIndex - startIndex + 1);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(message.Name));
        var value = BinaryPrimitives.ReadUInt64BigEndian(hash);
        return startIndex + (uint)(value % span);
    }

    private static string ResolveDomainName(string sourceFilePath)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath))
        {
            return string.Empty;
        }

        return Path.GetFileNameWithoutExtension(sourceFilePath).Trim();
    }

    private uint GetProtocolType(string interfaceType)
    {
        return interfaceType switch
        {
            "IMessage" when _isOuter => OpCodeType.OuterMessage,
            "IMessage" => OpCodeType.InnerMessage,
            "IRequest" when _isOuter => OpCodeType.OuterRequest,
            "IRequest" => OpCodeType.InnerRequest,
            "IResponse" when _isOuter => OpCodeType.OuterResponse,
            "IResponse" => OpCodeType.InnerResponse,
            "IAddressMessage" when !_isOuter => OpCodeType.InnerAddressMessage,
            "IAddressRequest" when !_isOuter => OpCodeType.InnerAddressRequest,
            "IAddressResponse" when !_isOuter => OpCodeType.InnerAddressResponse,
            "IAddressableMessage" when _isOuter => OpCodeType.OuterAddressableMessage,
            "IAddressableMessage" when !_isOuter => OpCodeType.InnerAddressableMessage,
            "IAddressableRequest" when _isOuter => OpCodeType.OuterAddressableRequest,
            "IAddressableRequest" when !_isOuter => OpCodeType.InnerAddressableRequest,
            "IAddressableResponse" when _isOuter => OpCodeType.OuterAddressableResponse,
            "IAddressableResponse" when !_isOuter => OpCodeType.InnerAddressableResponse,
            "ICustomRouteMessage" when _isOuter => OpCodeType.OuterCustomRouteMessage,
            "ICustomRouteRequest" when _isOuter => OpCodeType.OuterCustomRouteRequest,
            "ICustomRouteResponse" when _isOuter => OpCodeType.OuterCustomRouteResponse,
            "IRoamingMessage" when _isOuter => OpCodeType.OuterRoamingMessage,
            "IRoamingMessage" when !_isOuter => OpCodeType.InnerRoamingMessage,
            "IRoamingRequest" when _isOuter => OpCodeType.OuterRoamingRequest,
            "IRoamingRequest" when !_isOuter => OpCodeType.InnerRoamingRequest,
            "IRoamingResponse" when _isOuter => OpCodeType.OuterRoamingResponse,
            "IRoamingResponse" when !_isOuter => OpCodeType.InnerRoamingResponse,
            _ => throw new InvalidOperationException($"Unsupported interface type: {interfaceType}")
        };
    }
}
