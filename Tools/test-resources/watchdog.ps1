# External watchdog for test runs: samples the USER and GDI objects of the testhost processes whose command line
# contains -Match, writes one CSV line per sample, and stops such a process above -Limit USER objects.
# It never restarts anything and never touches a process whose command line does not match.
param(
    [Parameter(Mandatory = $true)][string]$Match,      # substring of the command line that identifies the watched testhost
    [Parameter(Mandatory = $true)][string]$Csv,        # output samples
    [Parameter(Mandatory = $true)][string]$StopFile,   # the watchdog ends when this file exists
    [int]$Limit = 2000,
    [int]$IntervalMs = 200
)

Add-Type -Namespace TestResources -Name Gui -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern uint GetGuiResources(System.IntPtr hProcess, uint uiFlags);
'@

$owned = @{}
$ignored = @{}
"timestamp,pid,user,gdi,user_peak,gdi_peak,private_mb,action" | Set-Content -Path $Csv -Encoding utf8

while (-not (Test-Path $StopFile)) {
    foreach ($p in Get-Process -Name testhost -ErrorAction SilentlyContinue) {
        if ($ignored.ContainsKey($p.Id)) { continue }
        if (-not $owned.ContainsKey($p.Id)) {
            $cmd = (Get-CimInstance Win32_Process -Filter "ProcessId=$($p.Id)" -ErrorAction SilentlyContinue).CommandLine
            if ($cmd -and $cmd.Contains($Match)) { $owned[$p.Id] = $true } else { $ignored[$p.Id] = $true; continue }
        }
        try {
            $h = $p.Handle
            $user = [TestResources.Gui]::GetGuiResources($h, 1)
            $gdi = [TestResources.Gui]::GetGuiResources($h, 0)
            $userPeak = [TestResources.Gui]::GetGuiResources($h, 4)
            $gdiPeak = [TestResources.Gui]::GetGuiResources($h, 2)
            $privateMb = [int]($p.PrivateMemorySize64 / 1MB)
            $action = ""
            if ($user -gt $Limit) {
                Stop-Process -Id $p.Id -Force
                $action = "killed"
            }
            "{0},{1},{2},{3},{4},{5},{6},{7}" -f (Get-Date -Format "o"), $p.Id, $user, $gdi, $userPeak, $gdiPeak, $privateMb, $action | Add-Content -Path $Csv -Encoding utf8
        } catch { }
    }
    Start-Sleep -Milliseconds $IntervalMs
}
