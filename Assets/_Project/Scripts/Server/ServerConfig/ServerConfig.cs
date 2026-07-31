using System;
using System.Globalization;
using UnityEngine;

namespace ColdChain.Server
{
    /// <summary>
    /// Dedicated Server 的可序列化默认配置，由 ServerInstaller 显示并保存在场景 Inspector 中。
    /// 定义监听端口、最大连接数、服务端 Tick Rate 和 Editor 测试开关，并负责读取命令行中的
    /// -port 与 -maxConnections 覆盖值以及执行范围校验，但不会直接修改 Mirror 或启动服务器。
    /// </summary>
    [Serializable]
    public sealed class ServerConfig
    {
        [SerializeField]
        [Range(1, 65535)]
        private int port = 7777;

        [SerializeField]
        [Min(1)]
        private int maxConnections = 100;

        [SerializeField]
        [Min(1)]
        private int tickRate = 30;

        [SerializeField]
        private bool startInEditor = true;

        public int Port => port;
        public int MaxConnections => maxConnections;
        public int TickRate => tickRate;
        public bool StartInEditor => startInEditor;

        public bool TryResolve(string[] arguments, out ResolvedServerConfig resolved, out string error)
        {
            int resolvedPort = port;
            int resolvedMaxConnections = maxConnections;

            if (!TryReadIntegerOption(arguments, "-port", ref resolvedPort, out error) ||
                !TryReadIntegerOption(arguments, "-maxConnections", ref resolvedMaxConnections, out error))
            {
                resolved = null;
                return false;
            }

            if (resolvedPort < 1 || resolvedPort > 65535)
            {
                resolved = null;
                error = $"Port {resolvedPort} is outside the valid range 1-65535.";
                return false;
            }

            if (resolvedMaxConnections < 1)
            {
                resolved = null;
                error = $"Max connections must be greater than zero, but was {resolvedMaxConnections}.";
                return false;
            }

            if (tickRate < 1)
            {
                resolved = null;
                error = $"Tick rate must be greater than zero, but was {tickRate}.";
                return false;
            }

            resolved = new ResolvedServerConfig(resolvedPort, resolvedMaxConnections, tickRate);
            error = null;
            return true;
        }

        private static bool TryReadIntegerOption(
            string[] arguments,
            string option,
            ref int value,
            out string error)
        {
            error = null;

            if (arguments == null)
            {
                return true;
            }

            for (int index = 0; index < arguments.Length; index++)
            {
                if (!string.Equals(arguments[index], option, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                int valueIndex = index + 1;
                if (valueIndex >= arguments.Length)
                {
                    error = $"Command-line option {option} requires an integer value.";
                    return false;
                }

                if (!int.TryParse(
                        arguments[valueIndex],
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out int parsedValue))
                {
                    error = $"Command-line option {option} has invalid value '{arguments[valueIndex]}'.";
                    return false;
                }

                // If an option occurs more than once, the last value wins.
                value = parsedValue;
                index = valueIndex;
            }

            return true;
        }
    }

    /// <summary>
    /// ServerConfig 完成默认值合并、命令行覆盖和合法性校验后生成的只读运行时配置。
    /// ServerBootstrap 只使用该对象配置 Mirror 和 Telepathy，确保服务器启动阶段接收到的
    /// 端口、最大连接数与 Tick Rate 已经确定且通过校验。
    /// </summary>
    public sealed class ResolvedServerConfig
    {
        public ResolvedServerConfig(int port, int maxConnections, int tickRate)
        {
            Port = port;
            MaxConnections = maxConnections;
            TickRate = tickRate;
        }

        public int Port { get; }
        public int MaxConnections { get; }
        public int TickRate { get; }
    }
}
