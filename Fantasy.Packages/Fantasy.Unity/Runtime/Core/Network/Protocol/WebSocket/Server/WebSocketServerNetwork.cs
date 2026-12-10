#if FANTASY_NET
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Fantasy.Async;
using Fantasy.Network.Interface;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
// ReSharper disable PossibleMultipleEnumeration
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
#pragma warning disable CS8625 // Cannot convert null literal to non-nullable reference type.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
namespace Fantasy.Network.WebSocket;

public class WebSocketServerNetwork : ANetwork
{
    private Random _random;
    private HttpListener _httpListener;
    private readonly Dictionary<uint, INetworkChannel> _connectionChannel = new Dictionary<uint, INetworkChannel>();

    public void Initialize(NetworkTarget networkTarget, int port)
    {
        base.Initialize(NetworkType.Server, NetworkProtocolType.WebSocket, networkTarget, false);
        
        try
        {
            _random = new Random();
            _httpListener = new HttpListener();
            StartAcceptAsync(port).Coroutine();
        }
        catch (HttpListenerException e) when (e.ErrorCode == 5)
        {
            Dispose();

            throw new Exception(
                $"如果看到如下错误请尝试下面的办法:" +
                $"1.用管理员运行CMD 输入命令: netsh http add urlacl url=http://+:{port}/ user=Everyone。" +
                $"2.用管理员身份运行编辑器或者程序。",
                e);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public override void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        if (_httpListener != null)
        {
            _httpListener.Close();
            _httpListener = null;
        }
        
        foreach (var channel in _connectionChannel.Values.ToArray())
        {
            channel.Dispose();
        }
        
        _connectionChannel.Clear();
        base.Dispose();
    }

    private static bool IsValidWebSocketRequest(HttpListenerRequest request)
    {
        // 检查必需的WebSocket握手头部
        var connectionHeader = request.Headers["Connection"];
        var upgradeHeader = request.Headers["Upgrade"];

        if (string.IsNullOrEmpty(connectionHeader) || string.IsNullOrEmpty(upgradeHeader))
        {
            return false;
        }

        // Connection头部应该包含"Upgrade" (不区分大小写)
        if (!connectionHeader.ToLower().Contains("upgrade"))
        {
            return false;
        }

        // Upgrade头部应该是"websocket" (不区分大小写)
        if (!upgradeHeader.ToLower().Contains("websocket"))
        {
            return false;
        }

        // 检查WebSocket版本 (可选但推荐)
        var versionHeader = request.Headers["Sec-WebSocket-Version"];
        if (!string.IsNullOrEmpty(versionHeader) && versionHeader != "13")
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// 从 HTTP 请求中解析真实客户端 IP；仅当直连对端命中受信任代理白名单时才按从右向左剥离可信代理的方式读取转发头。
    /// </summary>
    private static IPEndPoint GetRealClientIpEndPoint(HttpListenerRequest request)
    {
        return ResolveClientIpEndPoint(request.RemoteEndPoint, request.Headers, ProgramDefine.WebSocketTrustedProxies);
    }

    public static IPEndPoint ResolveClientIpEndPoint(
        IPEndPoint remoteEndPoint,
        NameValueCollection? headers,
        IReadOnlyList<string>? trustedProxies)
    {
        if (headers == null || trustedProxies == null || trustedProxies.Count == 0)
        {
            return remoteEndPoint;
        }

        if (!IsTrustedProxy(remoteEndPoint.Address, trustedProxies))
        {
            return remoteEndPoint;
        }

        var port = remoteEndPoint.Port;
        var forwardedFor = headers["X-Forwarded-For"];
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            var resolvedFromForwarded = ResolveFromForwardedFor(forwardedFor, trustedProxies);
            if (resolvedFromForwarded != null)
            {
                return new IPEndPoint(resolvedFromForwarded, port);
            }
        }

        if (TryParseIpFromHeader(headers["X-Real-IP"], out var realIpAddress) && realIpAddress != null)
        {
            return new IPEndPoint(realIpAddress, port);
        }

        if (TryParseIpFromHeader(headers["CF-Connecting-IP"], out var cfIpAddress) && cfIpAddress != null)
        {
            return new IPEndPoint(cfIpAddress, port);
        }

        return remoteEndPoint;
    }

    private static IPAddress? ResolveFromForwardedFor(string forwardedFor, IReadOnlyList<string> trustedProxies)
    {
        var hops = forwardedFor.Split(',', StringSplitOptions.RemoveEmptyEntries);
        IPAddress? lastTrusted = null;

        for (var i = hops.Length - 1; i >= 0; i--)
        {
            var hopSpan = hops[i].AsSpan().Trim();
            if (hopSpan.Length == 0 || !IPAddress.TryParse(hopSpan, out var hopAddress))
            {
                return lastTrusted;
            }

            if (IsTrustedProxy(hopAddress, trustedProxies))
            {
                lastTrusted = hopAddress;
                continue;
            }

            return hopAddress;
        }

        return lastTrusted;
    }

    private static bool IsTrustedProxy(IPAddress address, IReadOnlyList<string> trustedProxies)
    {
        var normalized = NormalizeIpAddress(address);
        for (var i = 0; i < trustedProxies.Count; i++)
        {
            var entry = trustedProxies[i];
            if (!string.IsNullOrWhiteSpace(entry) && TryMatchTrustedEntry(normalized, entry.AsSpan().Trim()))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryMatchTrustedEntry(IPAddress candidate, ReadOnlySpan<char> entry)
    {
        var slashIndex = entry.IndexOf('/');
        if (slashIndex < 0)
        {
            return IPAddress.TryParse(entry, out var exactIp) && NormalizeIpAddress(exactIp).Equals(candidate);
        }

        var networkSpan = entry.Slice(0, slashIndex).Trim();
        var prefixSpan = entry.Slice(slashIndex + 1).Trim();
        if (!IPAddress.TryParse(networkSpan, out var networkIp) || !int.TryParse(prefixSpan, out var prefixLength))
        {
            return false;
        }

        var isMappedIpv6 = networkIp.IsIPv4MappedToIPv6;
        var normalizedNetwork = NormalizeIpAddress(networkIp);
        if (normalizedNetwork.AddressFamily != candidate.AddressFamily)
        {
            return false;
        }

        if (isMappedIpv6)
        {
            if (prefixLength < 96 || prefixLength > 128)
            {
                return false;
            }

            prefixLength -= 96;
        }

        var networkBytes = normalizedNetwork.GetAddressBytes();
        var candidateBytes = candidate.GetAddressBytes();
        var maxBits = networkBytes.Length * 8;
        if (prefixLength < 0 || prefixLength > maxBits)
        {
            return false;
        }

        var fullBytes = prefixLength / 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (networkBytes[i] != candidateBytes[i])
            {
                return false;
            }
        }

        var remainingBits = prefixLength % 8;
        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)(0xFF << (8 - remainingBits));
        return (networkBytes[fullBytes] & mask) == (candidateBytes[fullBytes] & mask);
    }

    private static IPAddress NormalizeIpAddress(IPAddress address)
    {
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }

    /// <summary>
    /// 尝试从HTTP头部值解析IP地址,使用Span避免字符串分配
    /// </summary>
    private static bool TryParseIpFromHeader(string? headerValue, out IPAddress? ipAddress)
    {
        if (!string.IsNullOrEmpty(headerValue))
        {
            var span = headerValue.AsSpan().Trim();
            if (span.Length > 0 && IPAddress.TryParse(span, out ipAddress))
            {
                return true;
            }
        }

        ipAddress = null;
        return false;
    }

    private async FTask StartAcceptAsync(int port)
    {
        var scene = Scene;
        var listenUrl = $"http://+:{port}/";
        _httpListener.Prefixes.Add(listenUrl);
        _httpListener.Start();
        Log.Info($"SceneConfigId = {Scene.SceneConfigId} WebSocketServer Listen {listenUrl}");
        
        while (!IsDisposed)
        {
            WebSocketServerNetworkChannel? channel = null;
            System.Net.WebSockets.WebSocket? acceptedWebSocket = null;
            HttpListenerResponse? acceptedHttpResponse = null;
            
            try
            {
                var httpListenerContext = await _httpListener.GetContextAsync();
                
                if (IsDisposed)
                {
                    httpListenerContext.Response.Close();
                    break;
                }
                
                // 验证WebSocket握手请求头部
                if (!IsValidWebSocketRequest(httpListenerContext.Request))
                {
                    httpListenerContext.Response.StatusCode = 400;
                    httpListenerContext.Response.StatusDescription = "Bad Request - Invalid WebSocket headers";
                    httpListenerContext.Response.Close();
                    continue;
                }
                
                var httpResponse = httpListenerContext.Response;
                acceptedHttpResponse = httpResponse;
                
                var webSocketContext = await httpListenerContext.AcceptWebSocketAsync(null);
                await scene.SwitchToSceneThread();
                acceptedWebSocket = webSocketContext.WebSocket;
                
                if (IsDisposed)
                {
                    break;
                }
                
                var channelId = 0xC0000000 | (uint) _random.Next();
                while (_connectionChannel.ContainsKey(channelId))
                {
                    channelId = 0xC0000000 | (uint) _random.Next();
                }

                // 从HTTP请求头中获取真实客户端IP(处理Nginx等反向代理)
                var realClientEndPoint = GetRealClientIpEndPoint(httpListenerContext.Request);
                
                channel = new WebSocketServerNetworkChannel(
                    this, 
                    channelId, 
                    webSocketContext, 
                    httpResponse,
                    realClientEndPoint);
                
                // Channel 构造成功后，WebSocket 和 Response 的所有权转交给 Channel。
                acceptedWebSocket = null;
                acceptedHttpResponse = null;
                
                _connectionChannel.Add(channelId, channel);
                channel.Start();
            }
            catch (Exception e)
            {
                channel?.Dispose();

                if (!IsDisposed)
                {
                    Log.Error(e);
                }
            }
            finally
            {
                // Channel 尚未接管时，由接入循环负责释放。
                try
                {
                    acceptedWebSocket?.Dispose();
                }
                finally
                {
                    try
                    {
                        acceptedHttpResponse?.Close();
                    }
                    catch
                    {
                        // 关闭过程中的异常可以忽略
                    }
                }
            }
        }
    }
    
    public override void RemoveChannel(uint channelId)
    {
        if (IsDisposed || !_connectionChannel.Remove(channelId, out var channel))
        {
            return;
        }
        
        if (channel.IsDisposed)
        {
            return;
        }

        channel.Dispose();
    }
}
#endif
