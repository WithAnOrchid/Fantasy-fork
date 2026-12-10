using System;
#if FANTASY_NET
using Fantasy.Network;
using Fantasy.Platform.Net;

#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
#endif

namespace Fantasy
{
    /// <summary>
    /// 程序定义
    /// </summary>
    public static class ProgramDefine
    {
        /// <summary>
        /// Fantasy版本。
        /// </summary>
        public const string VERSION = "Fantasy 2026.1.2003 Official version";
        /// <summary>
        /// 消息体最大长度(字节)。默认1024k。
        /// 注意:前后端设置的消息大小，一定要一样才可以，不然会不出现问题。
        /// </summary>
        public static int MaxMessageSize { get; set; } = ushort.MaxValue * 16;
        /// <summary>
        /// 用来表示是否在运行中
        /// </summary>
        internal static bool IsAppRunning;
#if FANTASY_NET
        /// <summary>
        /// App程序Id。
        /// </summary>
        public static uint ProcessId { get; internal set; }
        
        /// <summary>
        /// 应用程序的类型。
        /// </summary>
        public static string ProcessType { get; internal set; }
        
        /// <summary>
        /// 服务器运行模式，获取或设置服务器的运行模式。
        /// </summary>
        public static ProcessMode RuntimeMode { get; internal set; }
        
        /// <summary>
        /// 服务器启动组
        /// </summary>
        public static int StartupGroup { get; internal set; }
        
        /// <summary>
        /// 会话空闲检查超时时间。
        /// </summary>
        public static int SessionIdleCheckerTimeout { get; internal set; }
        
        /// <summary>
        /// 会话空闲检查间隔。
        /// </summary>
        public static int SessionIdleCheckerInterval { get; internal set; }

        /// <summary>
        /// 服务端外网 TCP 连接默认待发送字节上限（4 MB）。
        /// </summary>
        public const long DefaultOuterTcpMaxPendingSendBytes = 4 * 1024 * 1024;

        /// <summary>
        /// 服务端外网 TCP 连接默认最老未写出包龄硬限（15 秒）。
        /// </summary>
        public const long DefaultOuterTcpMaxPendingSendAgeMs = 15_000;

        /// <summary>
        /// 服务端外网 TCP 连接待发送字节硬上限；小于等于 0 表示不限。
        /// </summary>
        public static long OuterTcpMaxPendingSendBytes { get; set; } = DefaultOuterTcpMaxPendingSendBytes;

        /// <summary>
        /// 服务端外网 TCP 连接最老未写出包龄硬限（毫秒）；小于等于 0 表示不限。
        /// </summary>
        public static long OuterTcpMaxPendingSendAgeMs { get; set; } = DefaultOuterTcpMaxPendingSendAgeMs;

        /// <summary>
        /// 受信任的 WebSocket 反向代理 IP 或 CIDR 网段列表；为空时不信任任何代理转发头，仅使用直连对端 IP。
        /// </summary>
        public static string[] WebSocketTrustedProxies { get; set; } = Array.Empty<string>();
        
        /// <summary>
        /// 内部网络通讯协议类型。
        /// </summary>
        public static NetworkProtocolType InnerNetwork { get; internal set; }
        
        /// <summary>
        /// 默认Control Center批量心跳间隔，单位为秒。
        /// </summary>
        public const int DefaultControlCenterHeartbeatIntervalSeconds = 5;

        /// <summary>
        /// 默认Control Center服务实例租约时长，单位为秒。
        /// </summary>
        public const int DefaultControlCenterLeaseSeconds = 15;

        /// <summary>
        /// Control Center批量心跳间隔，单位为秒。
        /// </summary>
        public static int ControlCenterHeartbeatIntervalSeconds
        {
            get;
            internal set;
        } = DefaultControlCenterHeartbeatIntervalSeconds;

        /// <summary>
        /// Control Center服务实例租约时长，单位为秒。
        /// </summary>
        public static int ControlCenterLeaseSeconds
        {
            get;
            internal set;
        } = DefaultControlCenterLeaseSeconds;
#endif
    }
}