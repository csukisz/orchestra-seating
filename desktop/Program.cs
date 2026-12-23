// Orchestra seating planner for Windows.
// Serves the page to your own browser on this computer only, and keeps the charts in one file.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    const int FirstPort = 47615, LastPort = 47625;
    const string AppId = "orchestra-seating";
    const int MaxBytes = 50 * 1024 * 1024;
    static readonly object Gate = new object();
    static string dataFile, address;
    static byte[] page;

    [STAThread]
    static void Main(string[] args)
    {
        bool quiet = Array.IndexOf(args, "--no-browser") >= 0;
        string folder = Environment.GetEnvironmentVariable("ORCHESTRA_SEATING_DATA");
        if (string.IsNullOrEmpty(folder))
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Orchestra seating");
        dataFile = Path.Combine(folder, "seating.json");

        bool first;
        using (var mutex = new Mutex(true, @"Local\" + AppId, out first))
        {
            if (!first)
            {
                string running = FindRunning();
                if (running != null && !quiet) OpenBrowser(running);
                return;
            }
            try
            {
                Directory.CreateDirectory(folder);
                page = ReadPage();
                HttpListener listener = Listen();
                var worker = new Thread(delegate() { Serve(listener); });
                worker.IsBackground = true;
                worker.Start();
                if (!quiet) OpenBrowser(address);
                RunTray(folder);
                listener.Close();
            }
            catch (Exception e)
            {
                MessageBox.Show("The seating planner could not start.\n\n" + e.Message, "Orchestra seating", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    static byte[] ReadPage()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html"))
        using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
    }

    static HttpListener Listen()
    {
        for (int port = FirstPort; port <= LastPort; port++)
        {
            // "localhost" needs no administrator rights; Answer() turns away anything from the network
            var l = new HttpListener();
            l.Prefixes.Add("http://localhost:" + port + "/");
            try { l.Start(); address = "http://localhost:" + port + "/"; return l; }
            catch (HttpListenerException) { l.Close(); }
        }
        throw new Exception("Ports " + FirstPort + " to " + LastPort + " are all in use.");
    }

    static string FindRunning()
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            for (int port = FirstPort; port <= LastPort; port++)
            {
                string url = "http://localhost:" + port + "/";
                try
                {
                    var q = (HttpWebRequest)WebRequest.Create(url + "api/ping");
                    q.Timeout = 500; q.Proxy = null;
                    using (var a = q.GetResponse())
                    using (var r = new StreamReader(a.GetResponseStream()))
                        if (r.ReadToEnd() == AppId) return url;
                }
                catch (WebException) { }
            }
            Thread.Sleep(300);
        }
        return null;
    }

    static void OpenBrowser(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception) { MessageBox.Show("Open this address in your browser:\n\n" + url, "Orchestra seating"); }
    }

    static void RunTray(string folder)
    {
        Application.EnableVisualStyles();
        using (var icon = new NotifyIcon())
        using (var menu = new ContextMenuStrip())
        {
            menu.Items.Add("Open the seating planner", null, delegate { OpenBrowser(address); });
            menu.Items.Add("Show my saved file", null, delegate { Process.Start("explorer.exe", "\"" + folder + "\""); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { Application.Exit(); });
            icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            icon.Text = "Orchestra seating";
            icon.ContextMenuStrip = menu;
            icon.DoubleClick += delegate { OpenBrowser(address); };
            icon.Visible = true;
            icon.ShowBalloonTip(4000, "Orchestra seating is running", "Right-click this icon to open it again or quit.", ToolTipIcon.None);
            Application.Run();
            icon.Visible = false;
        }
    }

    static void Serve(HttpListener listener)
    {
        while (listener.IsListening)
        {
            HttpListenerContext c;
            try { c = listener.GetContext(); }
            catch (Exception) { return; }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Answer(c); }
                catch (Exception e)
                {
                    try { Send(c, 500, "text/plain", Encoding.UTF8.GetBytes(e.Message)); } catch (Exception) { }
                }
            });
        }
    }

    static void Answer(HttpListenerContext c)
    {
        string path = c.Request.Url.AbsolutePath, method = c.Request.HttpMethod;
        if (!IPAddress.IsLoopback(c.Request.RemoteEndPoint.Address)) { Send(c, 403, "text/plain", new byte[0]); return; }
        // other websites open in the same browser must not read or change the charts
        string origin = c.Request.Headers["Origin"], site = c.Request.Headers["Sec-Fetch-Site"];
        if ((origin != null && origin + "/" != address) || c.Request.UserHostName + "/" != address.Substring(7) ||
            (path.StartsWith("/api/") && site != null && site != "same-origin" && site != "none"))
        { Send(c, 403, "text/plain", new byte[0]); return; }

        if (path == "/" && method == "GET") Send(c, 200, "text/html; charset=utf-8", page);
        else if (path == "/api/ping") Send(c, 200, "text/plain", Encoding.UTF8.GetBytes(AppId));
        else if (path == "/api/data" && method == "GET")
        {
            byte[] data;
            lock (Gate) data = Load();
            c.Response.Headers["X-Rev"] = Rev(data);
            Send(c, 200, "application/json", data);
        }
        else if (path == "/api/data" && method == "PUT") Save(c);
        else Send(c, 404, "text/plain", new byte[0]);
    }

    static byte[] Load() { return File.Exists(dataFile) ? File.ReadAllBytes(dataFile) : Encoding.UTF8.GetBytes("{}"); }

    static string Rev(byte[] data)
    {
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(data), 0, 12).Replace("-", "");
    }

    static void Save(HttpListenerContext c)
    {
        byte[] body;
        if (c.Request.ContentType == null || !c.Request.ContentType.StartsWith("application/json") || c.Request.ContentLength64 > MaxBytes)
        { Send(c, 400, "text/plain", new byte[0]); return; }
        using (var m = new MemoryStream()) { c.Request.InputStream.CopyTo(m); body = m.ToArray(); }
        // a cut-off upload must never replace the good file
        if (body.Length < 2 || body.Length != c.Request.ContentLength64 || body[0] != '{' || body[body.Length - 1] != '}')
        { Send(c, 400, "text/plain", new byte[0]); return; }
        lock (Gate)
        {
            if (c.Request.Headers["X-Rev"] != Rev(Load())) { Send(c, 409, "text/plain", new byte[0]); return; }
            string next = dataFile + ".new";
            File.WriteAllBytes(next, body);
            if (File.Exists(dataFile)) File.Replace(next, dataFile, dataFile + ".bak");
            else File.Move(next, dataFile);
        }
        c.Response.Headers["X-Rev"] = Rev(body);
        Send(c, 200, "text/plain", new byte[0]);
    }

    static void Send(HttpListenerContext c, int status, string type, byte[] body)
    {
        c.Response.StatusCode = status;
        c.Response.ContentType = type;
        c.Response.Headers["Cache-Control"] = "no-store";
        c.Response.Headers["X-Content-Type-Options"] = "nosniff";
        c.Response.Headers["X-Frame-Options"] = "DENY";
        c.Response.ContentLength64 = body.Length;
        c.Response.OutputStream.Write(body, 0, body.Length);
        c.Response.Close();
    }
}
