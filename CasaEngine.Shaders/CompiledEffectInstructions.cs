using System;
using System.Collections.Generic;
using System.Text;

namespace CasaEngine.Shaders;

/// <summary>
/// Counts the instructions of the pixel programs of an effect compiled for OpenGL, whose file holds the GLSL text of each
/// program. An instruction is a line of <c>main()</c> that computes, writes, discards or branches: braces, <c>else</c> and empty
/// lines are not counted, and both branches of a condition are. The number compares two programs; it is not a duration.
/// </summary>
public static class CompiledEffectInstructions
{
    private static readonly byte[] ProgramStart = Encoding.ASCII.GetBytes("#ifdef GL_ES");

    /// <summary>The instructions of the pixel program of the first pass of <paramref name="technique"/>.</summary>
    /// <exception cref="ArgumentException">The code has no such technique.</exception>
    /// <exception cref="InvalidOperationException">The code is not an effect this counter reads.</exception>
    public static int CountPixelProgram(byte[] effectCode, string technique)
    {
        ArgumentNullException.ThrowIfNull(effectCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(technique);

        // The programs come first, each one after its length, in the order of their indices; the techniques come after them.
        var programs = new List<string>();
        int position = 0;
        int found;
        while ((found = effectCode.AsSpan(position).IndexOf(ProgramStart)) >= 0)
        {
            int start = position + found;
            int length = start >= 4 ? BitConverter.ToInt32(effectCode, start - 4) : 0;
            if (length <= 0 || length > effectCode.Length - start)
            {
                throw new InvalidOperationException("A program of the effect has no readable length.");
            }

            programs.Add(Encoding.ASCII.GetString(effectCode, start, length));
            position = start + length;
        }

        // A technique is its name, its annotation count, its pass count, then for each pass a name, an annotation count and the
        // indices of the vertex and of the pixel program.
        byte[] name = Encoding.UTF8.GetBytes(technique);
        var entry = new byte[name.Length + 1];
        entry[0] = checked((byte)name.Length);
        name.CopyTo(entry, 1);

        int offset = effectCode.AsSpan(position).IndexOf(entry);
        if (offset < 0)
        {
            throw new ArgumentException($"The effect has no technique '{technique}'.", nameof(technique));
        }

        int cursor = position + offset + entry.Length;
        int annotations = ReadInt32(effectCode, ref cursor);
        int passes = ReadInt32(effectCode, ref cursor);
        int passNameLength = effectCode[cursor++];
        cursor += passNameLength;
        int passAnnotations = ReadInt32(effectCode, ref cursor);
        ReadInt32(effectCode, ref cursor);
        int pixelProgram = ReadInt32(effectCode, ref cursor);
        if (annotations != 0 || passes < 1 || passAnnotations != 0 || pixelProgram < 0 || pixelProgram >= programs.Count)
        {
            throw new InvalidOperationException($"The technique '{technique}' of the effect cannot be read.");
        }

        return CountMain(programs[pixelProgram]);
    }

    /// <summary>The instructions of the <c>main()</c> of a GLSL program.</summary>
    internal static int CountMain(string program)
    {
        int main = program.IndexOf("void main()", StringComparison.Ordinal);
        if (main < 0)
        {
            throw new InvalidOperationException("The program has no main().");
        }

        int count = 0;
        foreach (string raw in program.Substring(main).Split('\n'))
        {
            string line = raw.Trim();
            if (line.EndsWith(';') || line.StartsWith("if ", StringComparison.Ordinal) || line.StartsWith("if(", StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    private static int ReadInt32(byte[] code, ref int cursor)
    {
        int value = BitConverter.ToInt32(code, cursor);
        cursor += sizeof(int);
        return value;
    }
}
