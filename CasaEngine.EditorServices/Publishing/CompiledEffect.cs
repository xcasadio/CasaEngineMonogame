namespace CasaEngine.EditorServices.Publishing;

/// <summary>What compiling an effect source gave: the compiled code, or null with the messages of the compiler.</summary>
public sealed record CompiledEffect(byte[]? ByteCode, string Log);
