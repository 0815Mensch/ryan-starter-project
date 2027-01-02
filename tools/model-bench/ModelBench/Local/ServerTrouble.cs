namespace ModelBench.Local;

internal static class ServerTrouble
{
    // How Ollama begins the errors of a crash, of a model it cannot load and of a full queue.
    // Only the beginning is safe to read: the rest of another error may quote what the model wrote.
    private static readonly string[] Beginnings =
    [
        "model runner has unexpectedly stopped",
        "an error was encountered while running the model",
        "llama runner process",
        "llama-server process",
        "llama-server stream ended",
        "error reading ll",
        "mlx runner exited unexpectedly",
        "mlx runner failed",
        "mlx runner stream ended",
        "llama-server reported out-of-memory",
        "llama-server startup failed",
        "error starting llama-server",
        "error starting runner",
        "failed to start mlx runner",
        "timed out waiting for llama",
        "timeout waiting for mlx runner",
        "do load request",
        "read load request",
        "load unmarshal",
        "model requires more system memory",
        "failed to allocate memory for model",
        "failed to commit memory for model",
        "memory layout cannot be allocated",
        "failed to initialize model",
        "failed to initialize baackend", // Ollama spells it so.
        "model failed to load",
        "unable to load model",
        "unexpected server status",
        "health resp:",
        "server busy",
    ];

    public static bool IsNamedIn(string error) =>
        Array.Exists(Beginnings, beginning => error.StartsWith(beginning, StringComparison.OrdinalIgnoreCase));
}
