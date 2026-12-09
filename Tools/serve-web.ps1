# Grapple Strike - local web server for the browser version (Builds\WebGL).
#   powershell -ExecutionPolicy Bypass -File Tools\serve-web.ps1            # whole network (other PCs and phones on the Wi-Fi can open it)
#   powershell -ExecutionPolicy Bypass -File Tools\serve-web.ps1 -LocalOnly # only this PC (http://localhost:8080)
# Serves only the files inside Builds\WebGL. The .gz files go out with "Content-Encoding: gzip" (the browser unpacks them).
# Ctrl+C stops it.
param(
    [int]$Port = 8080,
    [switch]$LocalOnly,
    [switch]$NoBrowser,
    [string]$Root = (Join-Path $PSScriptRoot '..\Builds\WebGL')
)

$Root = [IO.Path]::GetFullPath($Root)
if (-not (Test-Path (Join-Path $Root 'index.html'))) {
    Write-Host "Nao achei $Root\index.html. Gere a versao de navegador primeiro (menu GrappleStrike > Build Web Player)." -ForegroundColor Red
    exit 1
}

Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public static class GsWebServer
{
    static string root;

    static string TypeOf(string path)
    {
        string p = path.ToLowerInvariant();
        if (p.EndsWith(".gz")) p = p.Substring(0, p.Length - 3);
        if (p.EndsWith(".html")) return "text/html; charset=utf-8";
        if (p.EndsWith(".js")) return "application/javascript";
        if (p.EndsWith(".wasm")) return "application/wasm";
        if (p.EndsWith(".css")) return "text/css";
        if (p.EndsWith(".json")) return "application/json";
        if (p.EndsWith(".png")) return "image/png";
        if (p.EndsWith(".jpg")) return "image/jpeg";
        if (p.EndsWith(".ico")) return "image/x-icon";
        if (p.EndsWith(".svg")) return "image/svg+xml";
        return "application/octet-stream";
    }

    public static void Run(string dir, IPAddress bind, int port)
    {
        root = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
        var listener = new TcpListener(bind, port);
        listener.Start();
        while (true)
        {
            TcpClient c = listener.AcceptTcpClient();
            ThreadPool.QueueUserWorkItem(Handle, c);
        }
    }

    static void Handle(object state)
    {
        var c = (TcpClient)state;
        try
        {
            using (c)
            using (NetworkStream ns = c.GetStream())
            {
                ns.ReadTimeout = 15000;
                var reader = new StreamReader(ns, Encoding.ASCII, false, 1024, true);
                string first = reader.ReadLine();
                if (first == null) return;
                string line;
                while (!string.IsNullOrEmpty(line = reader.ReadLine())) { }
                string[] parts = first.Split(' ');
                if (parts.Length < 2) return;
                string method = parts[0];
                string url = parts[1];
                int q = url.IndexOf('?');
                if (q >= 0) url = url.Substring(0, q);
                url = Uri.UnescapeDataString(url).Replace('/', '\\').TrimStart('\\');
                if (url.Length == 0) url = "index.html";
                string full = Path.GetFullPath(Path.Combine(root, url));
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
                {
                    Write(ns, "HTTP/1.1 404 Not Found\r\nContent-Length: 9\r\nConnection: close\r\n\r\nNot found");
                    return;
                }
                var fi = new FileInfo(full);
                var sb = new StringBuilder();
                sb.Append("HTTP/1.1 200 OK\r\n");
                sb.Append("Content-Type: ").Append(TypeOf(full)).Append("\r\n");
                if (full.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)) sb.Append("Content-Encoding: gzip\r\n");
                sb.Append("Content-Length: ").Append(fi.Length).Append("\r\n");
                sb.Append("Cache-Control: no-cache\r\n");
                sb.Append("Connection: close\r\n\r\n");
                Write(ns, sb.ToString());
                if (method != "HEAD")
                    using (var fs = File.OpenRead(full)) fs.CopyTo(ns, 1 << 16);
                Console.WriteLine(DateTime.Now.ToString("HH:mm:ss") + "  " + ((IPEndPoint)c.Client.RemoteEndPoint).Address + "  " + url);
            }
        }
        catch (Exception) { }
    }

    static void Write(Stream s, string text)
    {
        byte[] b = Encoding.ASCII.GetBytes(text);
        s.Write(b, 0, b.Length);
    }
}
'@

$bind = if ($LocalOnly) { [Net.IPAddress]::Loopback } else { [Net.IPAddress]::Any }
$ips = @([Net.Dns]::GetHostAddresses([Net.Dns]::GetHostName()) | Where-Object { $_.AddressFamily -eq 'InterNetwork' -and -not [Net.IPAddress]::IsLoopback($_) } | ForEach-Object { $_.ToString() })
Write-Host ""
Write-Host "Grapple Strike no navegador" -ForegroundColor Yellow
Write-Host "  Neste PC:    http://localhost:$Port"
if (-not $LocalOnly) { foreach ($ip in $ips) { Write-Host "  Na sua rede: http://${ip}:$Port" } }
Write-Host "  Multiplayer: abra o GrappleStrike.exe neste PC e clique em HOSPEDAR NA REDE (NAVEGADOR)."
Write-Host "  Ctrl+C para parar."
Write-Host ""
if (-not $NoBrowser) { Start-Process "http://localhost:$Port" }
[GsWebServer]::Run($Root, $bind, $Port)
