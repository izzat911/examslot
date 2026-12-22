using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Npgsql;
using SharpCompress.Compressors.Xz;

// Only the local launch profile uses this helper. No team credentials are needed.
sealed class LocalDatabase : IDisposable
{
    const string Version = "16.16.0";
    const string Admin = "examoffice.demo@gmail.com";
    // A fresh code per local run. Existing account passwords stay the same.
    readonly string signupCode = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
    readonly string home = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ExamSlot",
        "AdminLocal16"
    );
    string Engine => Path.Combine(home, "postgres-" + Version);
    string Data => Path.Combine(home, "data");

    string FileName(string name) =>
        Path.Combine(Engine, "bin", name + (OperatingSystem.IsWindows() ? ".exe" : ""));

    bool running;
    FileStream? lease;

    // The portable distribution is a ZIP containing one compressed PostgreSQL archive.
    // Verify the full download against a pinned digest before extracting any files.
    async Task InstallAsync()
    {
        if (File.Exists(FileName("pg_ctl")))
            return;
        if (
            RuntimeInformation.ProcessArchitecture != Architecture.X64
            || !(OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        )
            throw new PlatformNotSupportedException(
                "Use x64 Windows or x64 Linux for the local profile."
            );
        var os = OperatingSystem.IsWindows() ? "windows" : "linux";
        var expected = OperatingSystem.IsWindows()
            ? "F9244F7A47415F8B777B6113B59209033DE598965340926D992A70DCF3F557AD"
            : "585C1697098E5FBC8716B26901CDB3A829E6F3BE5B5EFA13DFE87B7E5CC55F5B";
        var package = $"embedded-postgres-binaries-{os}-amd64";
        var url =
            $"https://repo.maven.apache.org/maven2/io/zonky/test/postgres/{package}/{Version}/{package}-{Version}.jar";
        Console.WriteLine("First launch: downloading portable PostgreSQL 16 from Maven Central...");
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var bytes = await client.GetByteArrayAsync(url);
        if (Convert.ToHexString(SHA256.HashData(bytes)) != expected)
            throw new InvalidDataException(
                "PostgreSQL download did not match its checksum. Check your connection."
            );
        using var zip = new ZipArchive(new MemoryStream(bytes));
        using var entry = zip.GetEntry($"postgres-{os}-x86_64.txz")!.Open();
        using var packed = new MemoryStream();
        await entry.CopyToAsync(packed);
        packed.Position = 0;
        var staging = Directory.CreateDirectory(Engine + "-" + Guid.NewGuid().ToString("N"));
        try
        {
            if (os == "windows")
                await ExtractWindowsAsync(packed, staging.FullName);
            else
            {
                using var unpack = new XZStream(packed);
                TarFile.ExtractToDirectory(unpack, staging.FullName, false);
            }

            var suffix = os == "windows" ? ".exe" : "";
            foreach (var name in new[] { "pg_ctl", "postgres", "initdb" })
                if (!File.Exists(Path.Combine(staging.FullName, "bin", name + suffix)))
                    throw new InvalidDataException("Missing PostgreSQL program: " + name);
            var share = Path.Combine(staging.FullName, "share");
            if (os == "linux")
                share = Path.Combine(share, "postgresql");
            if (!File.Exists(Path.Combine(share, "postgres.bki")))
                throw new InvalidDataException("Missing PostgreSQL initialization files.");
            Directory.Move(staging.FullName, Engine);
        }
        finally
        {
            // Only discard this attempt's temporary files. Never touch the user's data folder.
            if (Directory.Exists(staging.FullName))
                try { Directory.Delete(staging.FullName, recursive: true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }
    }

    // Use Windows' built-in extractor on the verified package. Some versions
    // of tar.exe lack XZ support, so a managed reader is available as well.
    static async Task ExtractWindowsAsync(MemoryStream packed, string folder)
    {
        var tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
        if (File.Exists(tar))
        {
            var archive = folder + ".txz";
            try
            {
                await using (var file = new FileStream(archive, FileMode.CreateNew, FileAccess.Write))
                    await packed.CopyToAsync(file);
                var start = new ProcessStartInfo(tar) { UseShellExecute = false };
                foreach (var arg in new[] { "-xf", archive, "-C", folder })
                    start.ArgumentList.Add(arg);
                using var proc = Process.Start(start);
                if (proc != null)
                {
                    await proc.WaitForExitAsync();
                    if (proc.ExitCode == 0)
                        return;
                }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                Console.WriteLine("Windows tar could not start: " + ex.Message);
            }
            finally
            {
                File.Delete(archive);
            }
            Console.WriteLine("Retrying extraction with the built-in .NET reader...");
        }

        // The pinned Windows archive contains only regular files and directories.
        // Copy their contents without trying to restore Unix file metadata.
        packed.Position = 0;
        using var unpack = new XZStream(packed);
        using var reader = new TarReader(unpack);
        var root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
        while (reader.GetNextEntry() is { } item)
        {
            if (item.EntryType == TarEntryType.Directory)
                continue;
            var path = Path.GetFullPath(item.Name, root);
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                || item.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile))
                throw new InvalidDataException("Unexpected PostgreSQL file: " + item.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var output = File.Create(path);
            item.DataStream?.CopyTo(output);
        }
    }

    int Run(string tool, params string[] args)
    {
        var start = new ProcessStartInfo(FileName(tool))
        {
            UseShellExecute = false,
            WorkingDirectory = home,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new Exception($"Cannot start {tool}.");
        process.WaitForExit();
        return process.ExitCode;
    }

    string Secret(string file, int bytes = 16)
    {
        var path = Path.Combine(home, file);
        if (!File.Exists(path))
            File.WriteAllText(path, Convert.ToHexString(RandomNumberGenerator.GetBytes(bytes)));
        return File.ReadAllText(path).Trim();
    }

    public async Task ConfigureAsync(WebApplicationBuilder builder)
    {
        Directory.CreateDirectory(home);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(
                home,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );
        try
        {
            lease = File.Open(
                Path.Combine(home, "running.lock"),
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None
            );
        }
        catch (IOException)
        {
            throw new InvalidOperationException(
                "ExamSlot is already open. Check http://127.0.0.1:5088 or close the previous terminal first."
            );
        }
        await InstallAsync();
        var password = Secret("database.key");
        if (!Directory.Exists(Data))
        {
            var next = Data + "-" + Guid.NewGuid().ToString("N");
            if (
                Run(
                    "initdb",
                    "-D",
                    next,
                    "-E",
                    "UTF8",
                    "--locale=C",
                    "-U",
                    "examslot",
                    "-A",
                    "scram-sha-256",
                    "--pwfile=" + Path.Combine(home, "database.key")
                ) != 0
            )
                throw new Exception(
                    "Database initialization failed. Use a normal account with write access to the local app data folder."
                );
            Directory.Move(next, Data);
        }

        // Reuse our own server if the previous terminal was closed abruptly.
        int port;
        if (
            File.Exists(Path.Combine(Data, "postmaster.pid"))
            && Run("pg_ctl", "-D", Data, "status") == 0
        )
        {
            port = int.Parse(File.ReadLines(Path.Combine(Data, "postmaster.pid")).ElementAt(3));
        }
        else
        {
            using var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            string options = $"-h 127.0.0.1 -p {port}";
            if (!OperatingSystem.IsWindows())
                options += " -k /tmp";
            var log = Path.Combine(home, "postgres.log");
            if (Run("pg_ctl", "-D", Data, "-o", options, "-l", log, "-w", "start") != 0)
                throw new Exception($"Could not start local PostgreSQL. See {log}");
        }
        running = true;
        var cfg = builder.Configuration;
        cfg["Db:ConnectionString"] = new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = port,
            Database = "postgres",
            Username = "examslot",
            Password = password,
            SslMode = SslMode.Disable,
        }.ConnectionString;
        // Keep unexpired browser sessions valid across local server restarts.
        cfg["Jwt:Key"] = Secret("jwt.key", 32);
        cfg["Admin:Email"] = Admin;
        cfg["Admin:Password"] = Secret("office.key");
        cfg["Admin:SignupCode"] = signupCode;
        cfg["Mail:Host"] = "";
        builder.WebHost.UseUrls("http://127.0.0.1:5088");
    }

    public void OpenBrowser(string address)
    {
        string url = address.TrimEnd('/') + "/login";
        Console.WriteLine($"ExamSlot running at {url}");
        Console.WriteLine($"Administrator: {Admin}");
        Console.WriteLine($"Local demo password: {Secret("office.key")}");
        Console.WriteLine($"Admin signup code: {signupCode}");
        Console.WriteLine("Only use fictional student details. Press Ctrl+C to stop.");
        if (!OperatingSystem.IsWindows())
            return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            Console.WriteLine($"Open {url} in your browser.");
        }
    }

    // Start only once the shared API is listening. The web portal stays
    // available even when the desktop SDK or workload is missing.
    public void OpenDesktop(string address)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("EXAMSLOT_WEB_ONLY") == "1")
            return;

        var project = Path.Combine("ExamSlot.Admin", "ExamSlot.Admin.csproj");
        if (!File.Exists(project))
            return;

        try
        {
            Console.WriteLine("Opening the administrator desktop app. Keep this terminal open.");
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false };
            start.ArgumentList.Add("run");
            start.ArgumentList.Add("--project");
            start.ArgumentList.Add(project);
            start.Environment["EXAMSLOT_API"] = address;
            Process.Start(start)?.Dispose();
        }
        catch (Exception e)
        {
            Console.WriteLine("Desktop launch failed. The browser remains available. " + e.Message);
        }
    }

    public void Dispose()
    {
        if (running)
            Run("pg_ctl", "-D", Data, "-m", "fast", "-w", "stop");
        lease?.Dispose();
    }
}
