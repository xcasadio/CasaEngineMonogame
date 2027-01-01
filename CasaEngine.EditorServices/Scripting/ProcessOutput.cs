using System.Diagnostics;
using System.Text;

namespace CasaEngine.EditorServices.Scripting;

/// <summary>
/// What a process writes on its two outputs. They are read apart, so their lines arrive in no fixed order: a failure is
/// described with the error output first, then the rest.
/// </summary>
internal sealed class ProcessOutput
{
    private readonly StringBuilder _received = new();
    private readonly StringBuilder _errorOutput = new();
    private readonly StringBuilder _standardOutput = new();

    /// <summary>Every line, in the order of arrival.</summary>
    public string Received
    {
        get { lock (_received) { return _received.ToString(); } }
    }

    /// <summary>The lines of the error output, then those of the standard output.</summary>
    public string ErrorsFirst
    {
        get { lock (_received) { return _errorOutput.ToString() + _standardOutput; } }
    }

    /// <summary>Collects the outputs of <paramref name="process"/>, before they start being read.</summary>
    public void Collect(Process process)
    {
        process.OutputDataReceived += (_, line) => Add(_standardOutput, line.Data);
        process.ErrorDataReceived += (_, line) => Add(_errorOutput, line.Data);
    }

    private void Add(StringBuilder stream, string? line)
    {
        if (line != null)
        {
            lock (_received)
            {
                _received.AppendLine(line);
                stream.AppendLine(line);
            }
        }
    }
}
