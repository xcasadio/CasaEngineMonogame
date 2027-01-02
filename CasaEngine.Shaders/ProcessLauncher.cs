using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using CasaEngine.Processes;

namespace CasaEngine.Shaders;

// source copy and modified from MonoGame
// MonoGame - Copyright (C) The MonoGame Team
// This file is subject to the terms and conditions defined in
// file 'Licences\MonoGame.txt', which is part of this source code package.
public static class ProcessLauncher
{
    // A program started without a window gets a console of its own, in the OEM code page of the system, and writes in it.
    private static readonly Encoding ConsoleEncoding =
        CodePagesEncodingProvider.Instance.GetEncoding((int)GetOEMCP()) ?? Encoding.UTF8;

    [DllImport("kernel32.dll")]
    private static extern uint GetOEMCP();

    /// <summary>How long a program is waited for once it has started, when the caller gives no limit of its own.</summary>
    public static readonly TimeSpan DefaultRunTimeout = TimeSpan.FromMinutes(2);

    /// <exception cref="TimeoutException">The program could not be started in time, or did not end within
    /// <paramref name="runTimeout"/>; it is then stopped with the processes it started.</exception>
    public static int Run(string command, string arguments, out string stdout, out string stderr, string stdin = null,
        string workingDirectory = null, CancellationToken cancellation = default, TimeSpan? runTimeout = null)
    {
        // This particular case is likely to be the most common and thus
        // warrants its own specific error message rather than falling
        // back to a general exception from Process.Start()
        //var fullPath = FindCommand(command);
        //if (string.IsNullOrEmpty(fullPath))
        //    throw new Exception(string.Format("Couldn't locate external tool '{0}'.", command));

        // We can't reference ref or out parameters from within
        // lambdas (for the thread functions), so we have to store
        // the data in a temporary variable and then assign these
        // variables to the out parameters.
        var stdoutTemp = string.Empty;
        var stderrTemp = string.Empty;

        var processInfo = new ProcessStartInfo
        {
            Arguments = arguments,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            ErrorDialog = false,
            FileName = command,
            WorkingDirectory = workingDirectory ?? string.Empty,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };

        using var process = ProcessStarter.Shared.Start(processInfo, cancellation);

        // We have to run these in threads, because using ReadToEnd
        // on one stream can deadlock if the other stream's buffer is
        // full.
        var stdoutThread = new Thread(() => stdoutTemp = ReadToEnd(process.StandardOutput)) { IsBackground = true };
        var stderrThread = new Thread(() => stderrTemp = ReadToEnd(process.StandardError)) { IsBackground = true };

        stdoutThread.Start();
        stderrThread.Start();

        if (stdin != null)
        {
            process.StandardInput.Write(System.Text.Encoding.ASCII.GetBytes(stdin));
        }

        // Make sure interactive prompts don't block.
        process.StandardInput.Close();

        var limit = runTimeout ?? DefaultRunTimeout;
        if (!process.WaitForExit(limit))
        {
            Stop(process);
            throw new TimeoutException(
                $"'{Path.GetFileName(command)}' did not end in {limit.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)} s and was stopped.");
        }

        // A process the program left behind may keep an output open: what is not read by then is dropped.
        stdoutThread.Join(ProcessStarter.StopTimeout);
        stderrThread.Join(ProcessStarter.StopTimeout);

        stdout = stdoutTemp;
        stderr = stderrTemp;

        return process.ExitCode;
    }

    private static string ReadToEnd(StreamReader output)
    {
        try
        {
            var memory = new MemoryStream();
            output.BaseStream.CopyTo(memory);
            return ConsoleEncoding.GetString(memory.GetBuffer(), 0, (int)memory.Length);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // The program was stopped while its output was read.
            return string.Empty;
        }
    }

    // That process and those it started, through its handle: never by name.
    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit(ProcessStarter.StopTimeout);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It has ended by itself.
        }
    }
}