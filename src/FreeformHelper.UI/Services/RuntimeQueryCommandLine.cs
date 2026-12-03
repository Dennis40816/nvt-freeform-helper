// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.RuntimeQuery;

namespace FreeformHelper.UI.Services;

internal static class RuntimeQueryCommandLine
{
    private static readonly string[] _supportedCommands =
    {
        "help",
        "status",
        "selection",
        "terminal",
        "terminal-links",
        "pad",
        "notch",
        "multi-owner",
        "notch-stage",
        "notch-validation",
        "load-project",
        "run-step",
        "clear-step",
        "select-cad",
        "select-regular",
        "clear-selection",
        "set-tofull",
        "simulation",
        "export-notch",
    };

    public static bool TryHandleQueryCommand(string[] args, out int exitCode)
    {
        return Nvt.Core.RuntimeQuery.RuntimeQueryCommandLine.TryHandleQueryCommand(
            args, RuntimeQueryProtocol.PipeName, RuntimeQueryProtocol.Version,
            _supportedCommands, RuntimeQueryErrorMapper.Map, Console.Out, out exitCode);
    }

    internal static RuntimeQueryResponseEnvelope SendRequest(RuntimeQueryRequest request, int timeoutMs)
    {
        return RuntimeQueryIpcClient.SendRequest(
            RuntimeQueryProtocol.PipeName, request, timeoutMs, RuntimeQueryErrorMapper.Map);
    }
}
