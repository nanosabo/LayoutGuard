using System.Diagnostics;

namespace LayoutGuard;

internal static class UpdateApply
{
    private const string Script = """
        param(
            [string]$Target = "",
            [Parameter(Mandatory = $true)][string]$Source,
            [int]$WaitPid = 0,
            [string]$Mode = "copy",
            [string]$InstallDir = ""
        )
        $ErrorActionPreference = 'SilentlyContinue'
        $result = Join-Path (Split-Path -Parent $Source) 'apply.result'
        if ($WaitPid -gt 0) {
            Wait-Process -Id $WaitPid -Timeout 30 -ErrorAction SilentlyContinue
        }
        if ($Mode -eq 'setup') {
            $setupArgs = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART')
            if ($InstallDir -ne '') { $setupArgs += "/DIR=$InstallDir" }
            $proc = Start-Process -FilePath $Source -ArgumentList $setupArgs -Wait -PassThru
            if ($proc.ExitCode -eq 0) {
                Set-Content -LiteralPath $result -Value 'ok' -Encoding ascii
                exit 0
            }
            Set-Content -LiteralPath $result -Value 'fail' -Encoding ascii
            exit 1
        }
        for ($i = 0; $i -lt 40; $i++) {
            try {
                [System.IO.File]::Copy($Source, $Target, $true)
                Set-Content -LiteralPath $result -Value 'ok' -Encoding ascii
                Start-Process -FilePath $Target | Out-Null
                exit 0
            }
            catch {
                Start-Sleep -Milliseconds 300
            }
        }
        Set-Content -LiteralPath $result -Value 'fail' -Encoding ascii
        exit 1
        """;

    public static bool TryLaunchPending()
    {
        string? target = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(target))
            return false;

        bool failed = false;
        try
        {
            if (File.Exists(UpdateStore.ResultPath))
            {
                failed = File.ReadAllText(UpdateStore.ResultPath).Trim().Equals("fail", StringComparison.OrdinalIgnoreCase);
                File.Delete(UpdateStore.ResultPath);
            }
        }
        catch (Exception ex)
        {
            Log.Crash(ex, "update result read failed");
        }

        UpdateState state = UpdateStore.Load();
        if (failed)
        {
            state.ApplyOnNextLaunch = false;
            UpdateStore.Save(state);
            UpdateCenter.MarkReplaceFailed();
            return false;
        }

        if (!state.ApplyOnNextLaunch || !AppVersion.TryParse(state.Version, out Version version))
            return false;

        if (version <= AppVersion.Current || !UpdateStore.LooksLikePackage(UpdateStore.PackagePath))
        {
            state.ApplyOnNextLaunch = false;
            UpdateStore.Save(state);
            return false;
        }

        string source = Path.GetFullPath(UpdateStore.PackagePath);
        if (!state.Installer &&
            string.Equals(Path.GetFullPath(target), source, StringComparison.OrdinalIgnoreCase))
            return false;

        Launch(target, source, Environment.ProcessId, state.Installer);
        return true;
    }

    public static void Launch(string target, string source, int waitPid, bool installer)
    {
        Directory.CreateDirectory(UpdateStore.Folder);
        File.WriteAllText(UpdateStore.ScriptPath, Script);

        string powershell = Path.Combine(
            Environment.SystemDirectory,
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");

        var info = new ProcessStartInfo
        {
            FileName = powershell,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        info.ArgumentList.Add("-NoProfile");
        info.ArgumentList.Add("-ExecutionPolicy");
        info.ArgumentList.Add("Bypass");
        info.ArgumentList.Add("-WindowStyle");
        info.ArgumentList.Add("Hidden");
        info.ArgumentList.Add("-File");
        info.ArgumentList.Add(UpdateStore.ScriptPath);
        info.ArgumentList.Add("-Target");
        info.ArgumentList.Add(target);
        info.ArgumentList.Add("-Source");
        info.ArgumentList.Add(source);
        info.ArgumentList.Add("-WaitPid");
        info.ArgumentList.Add(waitPid.ToString());
        info.ArgumentList.Add("-Mode");
        info.ArgumentList.Add(installer ? "setup" : "copy");
        if (installer)
        {
            string? directory = UpdateStore.InstalledDirectory();
            if (!string.IsNullOrWhiteSpace(directory))
            {
                info.ArgumentList.Add("-InstallDir");
                info.ArgumentList.Add(directory);
            }
        }

        Process.Start(info);
    }
}
