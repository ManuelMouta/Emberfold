# Collects a Windows test report for issue #1: operating system, graphics
# card and driver, display size and scaling, then builds the game, runs the
# simulation tests and prints the fingerprint (the state hashes that must
# match the Mac). The build and the tests take a few minutes.
#
# Run from the root of a clone of the repository, in PowerShell:
#
#     powershell -ExecutionPolicy Bypass -File tools\check-windows.ps1
#
# Everything ends up in windows-check.txt in the current folder: paste its
# contents into a Windows test report (see the issue template), and tick the
# things a script cannot hear or see (sound, text cut off, trackpad gestures,
# full screen at 125% and 150%) by hand. Playing the exported build needs
# none of this: the script is only for reporting back. A missing step is
# reported in the file, never fatal to the rest of the report.
$ErrorActionPreference = 'Continue'
$Output = Join-Path (Get-Location) 'windows-check.txt'
$Lines = New-Object System.Collections.Generic.List[string]

function Add-Line([string]$Text)
{
    $Lines.Add($Text)
    Write-Host $Text
}

function Run-Step([string]$Title, [string]$File, [string[]]$Arguments)
{
    Add-Line ''
    Add-Line "== $Title =="
    Add-Line "   $File $($Arguments -join ' ')"
    $result = & $File @Arguments 2>&1
    foreach ($line in $result) { Add-Line "   $line" }
    Add-Line "   exit=$LASTEXITCODE"
}

Add-Line 'Emberfold Windows check (issue #1)'
Add-Line "Date: $(Get-Date -Format 'yyyy-MM-dd HH:mm')"

$os = Get-CimInstance Win32_OperatingSystem
Add-Line "Windows: $($os.Caption) $($os.Version) build $($os.BuildNumber) ($($os.OSArchitecture))"
$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
Add-Line "CPU: $($cpu.Name) ($env:PROCESSOR_ARCHITECTURE)"
foreach ($gpu in Get-CimInstance Win32_VideoController)
{
    Add-Line "Graphics: $($gpu.Name) driver $($gpu.DriverVersion)"
}

# Display size and scaling (125% is 120 DPI, 150% is 144 DPI, at 96 DPI per 100%).
try
{
    Add-Type -AssemblyName System.Windows.Forms
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen
    $dpi = [System.Windows.Forms.SystemInformation]::MonitorDpi
    $percent = [Math]::Round($dpi / 96 * 100)
    Add-Line "Display: $($screen.Bounds.Width)x$($screen.Bounds.Height) at ${dpi} DPI ($percent%)"
}
catch
{
    Add-Line 'Display: unknown (script could not read the screen)'
}

if (Get-Command git -ErrorAction SilentlyContinue)
{
    $commit = git rev-parse --short HEAD 2>$null
    if ($LASTEXITCODE -eq 0) { Add-Line "Game commit: $commit" }
}
else
{
    Add-Line 'Game commit: unknown (git not installed)'
}

if (Get-Command dotnet -ErrorAction SilentlyContinue)
{
    Add-Line ".NET SDK: $(dotnet --version)"
    Run-Step 'Build (Release, warnings are errors)' 'dotnet' @('build', 'Emberfold.sln', '-c', 'Release', '--nologo', '-v', 'quiet')
    if ($LASTEXITCODE -eq 0)
    {
        Run-Step 'Simulation tests' 'dotnet' @('test', 'src/Sim.Tests', '-c', 'Release', '--no-build', '--nologo', '-v', 'quiet')
        Run-Step 'Fingerprint (compare with docs/10-windows.md: only the first line may differ)' 'dotnet' @('run', '-c', 'Release', '--no-build', '--project', 'src/Sim.Bench', '--', '--fingerprint')
    }
    else
    {
        Add-Line 'Build failed: tests and fingerprint skipped (see the build output above).'
    }
}
else
{
    Add-Line '.NET SDK: not installed. Installing it is only needed for this script, not for playing the exported build.'
    Add-Line 'Build, tests and fingerprint skipped.'
}

Add-Line ''
Add-Line 'Still to confirm by hand (tick in the report):'
Add-Line '- The game starts and looks right (terrain, water, seasons)'
Add-Line '- There is sound'
Add-Line '- No text is cut off and the symbols show (play, pause, tick, diamond, arrows)'
Add-Line '- Mouse, keyboard and trackpad work (two-finger pan, pinch)'
Add-Line '- Full screen and display scaling at 125% and 150%'
Add-Line '- Saving, quitting, loading again, and opening a save copied from a Mac'
Add-Line ''
Add-Line 'Paste this file into a Windows test report on GitHub (New issue, Windows test report).'

$Lines | Set-Content -Path $Output -Encoding UTF8
Write-Host ''
Write-Host "Report written to $Output"
