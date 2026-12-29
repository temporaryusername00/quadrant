using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MultiRobloxGrid
{
    /// <summary>
    /// Adds an account by signing in on Roblox's own website.
    ///
    /// roblox.com/login runs in an embedded WebView2 browser with a throwaway profile. A small style sheet
    /// trims the page down to the login card and whatever verification Roblox asks for (captcha, 2-step
    /// code, email code). Nothing is typed for the user. As soon as Roblox sets the .ROBLOSECURITY cookie
    /// we keep it, close the browser and delete the profile.
    /// </summary>
    internal class SignInDialog : BaseForm
    {
        public Account Result;

        readonly Panel webPage = new Panel();
        readonly Panel cookiePage = new Panel();
        readonly Label webStatus = new Label();
        readonly FlatButton backBtn = new FlatButton("Back", ButtonKind.Ghost);
        readonly FlatButton useCookie = new FlatButton("Use a cookie", ButtonKind.Ghost);
        Panel bar;
        readonly LoadingView loading = new LoadingView();
        readonly LoadingView cookieLoading = new LoadingView { Dock = DockStyle.Fill, Visible = false };
        readonly TextField cookieBox = new TextField("_|WARNING:-DO-NOT-SHARE-THIS...");
        readonly Label cookieStatus = new Label();
        readonly FlatButton cookieBtn = new FlatButton("Add account", ButtonKind.Primary);

        WebView2 web;
        bool webReady, finishing, started, pageReady;
        DateTime readyAt;
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        readonly System.Text.StringBuilder timing = new System.Text.StringBuilder();
        string expectedUser;

        void Mark(string what) { timing.AppendLine(clock.ElapsedMilliseconds.ToString().PadLeft(6) + " ms  " + what); }
        readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer();

        static readonly Size WebSize = new Size(440, 640);   // logical px; scaled below
        static readonly Size CookieSize = new Size(400, 338);

        public SignInDialog(string username)
        {
            ExpectedUser = username;
            Soft = true;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Ui.S(WebSize.Width), Ui.S(WebSize.Height));

            BuildWeb();
            BuildCookie();
            foreach (var p in new[] { webPage, cookiePage })
            {
                p.Dock = DockStyle.Fill;
                p.BackColor = Ui.Bg;
                Controls.Add(p);
            }
            ShowPage(webPage);

            poll.Interval = 600;
            poll.Tick += delegate { Poll(); };
        }

        // ================================================================== layout

        void BuildWeb()
        {
            bar = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(46), BackColor = Ui.Bg };
            bar.Paint += (s, e) => { using (var p = new Pen(Ui.Line)) e.Graphics.DrawLine(p, 0, 0, bar.Width, 0); };
            useCookie.Size = new Size(Ui.S(112), Ui.S(30));
            useCookie.Click += delegate { ShowPage(cookiePage); cookieBox.Box.Focus(); };
            webStatus.Font = Ui.Small;
            webStatus.ForeColor = Ui.Muted;
            webStatus.TextAlign = ContentAlignment.MiddleLeft;
            webStatus.AutoEllipsis = true;
            webStatus.Text = "Loading roblox.com...";
            backBtn.Glyph = Ui.GBack;
            backBtn.Size = new Size(Ui.S(78), Ui.S(30));
            backBtn.Visible = false;
            backBtn.Click += delegate { if (webReady) web.CoreWebView2.Navigate("https://www.roblox.com/login"); };
            bar.Controls.Add(backBtn);
            bar.Controls.Add(webStatus);
            bar.Controls.Add(useCookie);
            bar.Resize += delegate { LayoutBar(); };

            // shown over the browser until the trimmed page is ready, so the full site never flashes
            loading.Dock = DockStyle.Fill;
            loading.SetText("Opening Roblox sign-in", "Getting the secure Roblox page ready");

            web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Ui.Bg };
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg };
            host.Controls.Add(loading);
            host.Controls.Add(web);
            webPage.Controls.Add(host);
            webPage.Controls.Add(bar);
        }

        static Label Lbl(string text, Font font, Color color, int x, int y, int w)
        {
            return new Label { Text = text, Font = font, ForeColor = color, Location = new Point(x, y), Size = new Size(w, TextRenderer.MeasureText("Ag", font).Height + 2), BackColor = Color.Transparent };
        }

        void BuildCookie()
        {
            int x = Ui.S(28), w = Ui.S(CookieSize.Width - 56), y = Ui.S(14), tx = x - Ui.S(3); // text starts where the boxes do
            cookiePage.Controls.Add(Lbl("Add with a cookie", Ui.Title, Ui.Text, tx, y, w));
            y += Ui.S(34);
            cookiePage.Controls.Add(new Label
            {
                Text = "1.  Sign in to roblox.com in your browser and press F12\n2.  Open Application, then Cookies, then roblox.com\n3.  Copy the value of .ROBLOSECURITY",
                Font = Ui.Body, ForeColor = Ui.Muted, Location = new Point(tx, y), Size = new Size(w + Ui.S(6), Ui.S(66))
            });
            y += Ui.S(80);
            cookiePage.Controls.Add(Lbl("Cookie value", Ui.Small, Ui.Muted, tx, y, w));
            cookieBox.SetBounds(x, y + Ui.S(20), w, Ui.S(36));
            cookieBox.Password = true;
            cookiePage.Controls.Add(cookieBox);
            y += Ui.S(60);
            cookieStatus.SetBounds(tx, y, w, Ui.S(34));
            cookieStatus.Text = "It works like a password: never share it with anyone.";
            y += Ui.S(42);
            cookieBtn.SetBounds(x, y, w, Ui.S(38));
            cookieBtn.Font = Ui.BodyBold;
            cookieBtn.Click += delegate { AddFromCookie(); };
            cookiePage.Controls.Add(cookieBtn);

            cookieStatus.Font = Ui.Small;
            cookieStatus.ForeColor = Ui.Muted;
            cookiePage.Controls.Add(cookieStatus);
            var back = new FlatButton("Back to Roblox sign-in", ButtonKind.Ghost) { Glyph = Ui.GBack };
            back.Bounds = new Rectangle(x - Ui.S(8), y + Ui.S(52), Ui.S(190), Ui.S(32));
            back.Click += delegate { ShowPage(webPage); };
            cookiePage.Controls.Add(back);
            cookieLoading.SetText("Adding your account", "Checking the cookie with Roblox");
            cookiePage.Controls.Add(cookieLoading);
        }

        void ShowPage(Panel p)
        {
            var logical = p == webPage ? WebSize : CookieSize;
            var size = new Size(Ui.S(logical.Width), Ui.S(logical.Height));
            if (ClientSize != size)
            {
                var c = new Point(Left + Width / 2, Top + Height / 2);
                ClientSize = size;
                if (IsHandleCreated) Location = new Point(c.X - Width / 2, Math.Max(0, c.Y - Height / 2));
            }
            p.Visible = true;
            p.BringToFront();
            (p == webPage ? cookiePage : webPage).Visible = false;
            AcceptButton = p == cookiePage ? cookieBtn : null;
            if (p == webPage && webReady) web.Focus();
        }

        void SetWebStatus(string text, bool error)
        {
            webStatus.Text = text;
            webStatus.ForeColor = error ? Ui.Red : Ui.Muted;
        }

        // ================================================================== browser

        /// <summary>
        /// Starts the browser and loads the login page without showing the window, so that
        /// clicking Add later shows a ready page instantly.
        /// </summary>
        public void Prepare()
        {
            if (started) return;
            started = true;
            IntPtr h1 = Handle, h2 = web.Handle; // the browser needs real window handles to load while hidden
            StartBrowser();
        }

        /// <summary>Who the user is signing in as (shown as a hint), or null for a new account.</summary>
        public string ExpectedUser
        {
            get { return expectedUser; }
            set { expectedUser = value; Text = value == null ? "Sign in to Roblox" : "Sign in again - " + value; }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Mark("dialog shown");
            Prepare();
            if (pageReady)
            {
                RevealPage();
                // a page that sat ready for a long time may hold stale security tokens: refresh it
                if (DateTime.UtcNow - readyAt > TimeSpan.FromMinutes(10)) web.CoreWebView2.Reload();
            }
        }

        async void StartBrowser()
        {
            try
            {
                Mark("starting browser");
                // One browser folder that is reused, so Roblox's ~120 scripts and styles come from the disk
                // cache after the first time instead of being downloaded on every sign-in. Everything
                // private in it (cookies, site storage, history, autofill) is wiped before and after each use.
                var env = await SharedEnvironment();
                if (IsDisposed) return;
                Mark("environment ready");
                await web.EnsureCoreWebView2Async(env);
                if (IsDisposed) return;
                Mark("browser ready");
                var core = web.CoreWebView2;
                var s = core.Settings;
                s.IsPasswordAutosaveEnabled = false;
                s.IsGeneralAutofillEnabled = false;
                s.AreDevToolsEnabled = false;
                s.IsStatusBarEnabled = false;
                s.AreDefaultContextMenusEnabled = false;
                s.IsZoomControlEnabled = false;
                s.AreBrowserAcceleratorKeysEnabled = false;
                try { core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark; } catch { }
                await WipePrivateData(core);
                Mark("private data wiped");

                await core.AddScriptToExecuteOnDocumentCreatedAsync(ReadyScript);
                core.WebMessageReceived += (o, a) =>
                {
                    string msg = null;
                    try { msg = a.TryGetWebMessageAsString(); } catch { }
                    if (msg == "mrg-ready") { Mark("login form visible"); OnPageReady(); }
                };
                if (Environment.GetEnvironmentVariable("MRG_TEST_NOCROP") != "1")
                    await core.AddScriptToExecuteOnDocumentCreatedAsync(CropScript.Replace("__CSS__", CropCss.Replace("__BG__", Ui.Hex(Ui.Bg))));
                core.NewWindowRequested += (o, a) =>
                {
                    Uri target;
                    bool roblox = Uri.TryCreate(a.Uri, UriKind.Absolute, out target) &&
                                  (target.Host == "roblox.com" || target.Host.EndsWith(".roblox.com", StringComparison.OrdinalIgnoreCase));
                    if (roblox) { a.Handled = true; core.Navigate(a.Uri); }
                    // anything else (Google / Apple sign-in) opens as a normal popup: those flows report
                    // back to this page through the popup, so they break if we navigate in place
                };
                core.NavigationStarting += (o, a) => { if (!finishing) SetWebStatus("Loading...", false); };
                core.DOMContentLoaded += (o, a) => Mark("DOMContentLoaded");
                if (Environment.GetEnvironmentVariable("MRG_TEST_NET") == "1") // test aid: log every request with timing
                {
                    core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                    core.WebResourceRequested += (o, a) => Mark("  -> " + a.ResourceContext + " " + a.Request.Uri);
                    core.WebResourceResponseReceived += (o, a) =>
                    {
                        try { Mark("  <- " + a.Response.StatusCode + " " + a.Request.Uri); } catch { }
                    };
                }
                core.NavigationCompleted += OnNavigationCompleted;
                webReady = true;
                core.Navigate(Environment.GetEnvironmentVariable("MRG_TEST_URL") ?? "https://www.roblox.com/login");
                poll.Start();
            }
            catch (Exception ex)
            {
                loading.Visible = false;
                SetWebStatus(ex is WebView2RuntimeNotFoundException
                    ? "Needs the Microsoft WebView2 Runtime. Use a cookie instead."
                    : "Couldn't open the Roblox page: " + ex.Message, true);
            }
        }

        void OnPageReady()
        {
            if (IsDisposed || finishing) return;
            if (!pageReady) readyAt = DateTime.UtcNow;
            pageReady = true;
            if (Visible) RevealPage();
            UpdateStatusForPage();
        }

        void RevealPage()
        {
            if (!loading.Visible) return;
            Ghost.Blend(loading, 200);
            loading.Visible = false;
            web.Focus();
            Mark("page revealed");
            string tf = Environment.GetEnvironmentVariable("MRG_TEST_TIMING");
            if (!string.IsNullOrEmpty(tf)) File.WriteAllText(tf, timing.ToString());
        }

        void UpdateStatusForPage()
        {
            if (web.CoreWebView2 == null || finishing) return;
            bool onLogin = IsLoginPage(web.CoreWebView2.Source);
            if (backBtn.Visible == onLogin) { backBtn.Visible = !onLogin; LayoutBar(); }
            if (!onLogin) { SetWebStatus("", false); return; }
            SetWebStatus(expectedUser == null
                ? "Sign in with the account you want to add."
                : "Sign in as " + expectedUser + ".", false);
        }

        async void OnNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (IsDisposed || web.CoreWebView2 == null || finishing) return;
            Mark("NavigationCompleted");
            OnPageReady();   // fallback if the ready signal never came
            if (!e.IsSuccess)
            {
                SetWebStatus("Couldn't reach roblox.com. Check your connection.", true);
                return;
            }
            // test aid: run a script file against the page and save the result
            string js = Environment.GetEnvironmentVariable("MRG_TEST_JS");
            string outFile = Environment.GetEnvironmentVariable("MRG_TEST_PROBE");
            if (!string.IsNullOrEmpty(js) && !string.IsNullOrEmpty(outFile) && File.Exists(js))
            {
                await Task.Delay(3000);
                string r = await web.CoreWebView2.ExecuteScriptAsync(File.ReadAllText(js));
                File.WriteAllText(outFile, web.CoreWebView2.Source + "\n" + r);
            }
        }

        static bool IsLoginPage(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) && u.AbsolutePath.TrimEnd('/').Equals("/login", StringComparison.OrdinalIgnoreCase);
        }

        void LayoutBar()
        {
            useCookie.Location = new Point(bar.Width - useCookie.Width - Ui.S(8), (bar.Height - useCookie.Height) / 2);
            backBtn.Location = new Point(Ui.S(6), (bar.Height - backBtn.Height) / 2);
            int sx = backBtn.Visible ? backBtn.Right + Ui.S(4) : Ui.S(14);
            webStatus.SetBounds(sx, 1, useCookie.Left - Ui.S(6) - sx, bar.Height - 1);
        }

        /// <summary>
        /// Tells the app the moment something the user can act on is on screen (the login form or a
        /// verification dialog), instead of waiting for every script and image on the page to finish.
        /// </summary>
        const string ReadyScript = @"(function(){
  if (window.top !== window) return;
  var sent = false;
  function check(){
    if (sent || !document.body) return;
    var els = document.querySelectorAll('#login-username, #login-section input, .modal-dialog, main input:not([type=hidden])');
    var shown = false;
    for (var i = 0; i < els.length; i++) if (els[i].offsetParent !== null) { shown = true; break; }
    if (shown) { sent = true; try { chrome.webview.postMessage('mrg-ready'); } catch (e) {} }
  }
  document.addEventListener('DOMContentLoaded', function(){
    check();
    if (!sent) new MutationObserver(check).observe(document.body, {childList:true, subtree:true});
  });
})();";

        /// <summary>
        /// Injected before Roblox's own scripts on every page. Hides the site's header, footer, nav,
        /// banners and background art so only the login card and any verification dialogs remain,
        /// centered on a background that matches this app.
        /// </summary>
        const string CropScript = @"(function(){
  if (window.top !== window) return;            // never touch captcha / verification iframes
  try {
    var sheet = new CSSStyleSheet();             // constructable sheets aren't blocked by the site's CSP
    sheet.replaceSync(`__CSS__`);
    var apply = function(){
      if (document.adoptedStyleSheets.indexOf(sheet) < 0)
        document.adoptedStyleSheets = document.adoptedStyleSheets.concat([sheet]);
    };
    apply();
    document.addEventListener('DOMContentLoaded', apply);
    setInterval(apply, 400);
    window.__mrgCrop = true;
  } catch (e) {}
})();";

        // Crop styles. Only hides/restyles Roblox's page chrome; the login form and any verification
        // dialog (captcha, 2-step, email code) are left exactly as Roblox renders them.
        const string CropCss =
            "#header,#top-app-banner,.search-overlay,#footer-container,footer,.rbx-footer,#navigation-container,#chat-container," +
            "#user-agreements-checker-container,#access-management-upsell-container{display:none!important}" +
            "html,body{background:__BG__!important;overflow-x:hidden!important;scrollbar-width:none!important}" +
            "::-webkit-scrollbar{width:0!important;height:0!important}" +
            "#wrap,#container-main,#content,#react-login-web-app,#background-image,.login-content-wrapper{" +
            "background:__BG__!important;background-image:none!important;padding:0!important;margin:0!important;" +
            "min-height:0!important;width:100%!important;max-width:none!important;box-shadow:none!important}" +
            ".login-content-wrapper{display:flex!important;justify-content:center!important;align-items:center!important;min-height:calc(100vh - 18px)!important}" +
            "#wrap{padding-top:18px!important}" +
            "#login-base{background:transparent!important;box-shadow:none!important;border:0!important;margin:0 auto!important;" +
            "width:100%!important;max-width:380px!important;min-height:0!important;height:auto!important}" +
            ".section-content.login-section{background:transparent!important;box-shadow:none!important;border:0!important}" +
            ".signup-option,#cookie-banner-wrapper{display:none!important}";
        // ================================================================== cookie capture

        async void Poll()
        {
            if (finishing || !webReady || web.CoreWebView2 == null) return;
            poll.Stop();
            try
            {
                var cookies = await web.CoreWebView2.CookieManager.GetCookiesAsync("https://www.roblox.com");
                var sec = cookies.FirstOrDefault(c => c.Name == ".ROBLOSECURITY" && !string.IsNullOrEmpty(c.Value));
                if (sec != null) { Finish(sec.Value); return; }
            }
            catch (Exception) { }
            finally
            {
                if (!finishing && !IsDisposed) poll.Start();
            }
        }

        async void Finish(string cookie)
        {
            finishing = true;
            poll.Stop();
            loading.SetText("Adding your account", "Checking your sign-in with Roblox");
            loading.Visible = true;          // hide the Roblox home page it redirects to
            loading.BringToFront();
            SetWebStatus("Signed in. Checking the account...", false);
            try
            {
                if (web.CoreWebView2 != null) await WipePrivateData(web.CoreWebView2); // the login now lives only in the app's encrypted store
                RobloxUser u = await Task.Run(() => RobloxApi.GetAuthenticatedUser(cookie));
                Result = new Account { UserId = u.Id, Username = u.Name, DisplayName = u.DisplayName, Cookie = cookie };
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                finishing = false;
                if (web.CoreWebView2 != null) web.CoreWebView2.Navigate("https://www.roblox.com/login");
                loading.Visible = false;
                loading.SetText("Opening Roblox sign-in", "Getting the secure Roblox page ready");
                SetWebStatus(ex.Message, true);
            }
        }

        async void AddFromCookie()
        {
            string c = cookieBox.Text.Trim();
            if (c.StartsWith(".ROBLOSECURITY=")) c = c.Substring(".ROBLOSECURITY=".Length);
            c = c.Trim().Trim(';', '"', ' ');
            if (c.Length < 100)
            {
                cookieStatus.ForeColor = Ui.Red;
                cookieStatus.Text = "That's too short to be a .ROBLOSECURITY cookie.";
                return;
            }
            cookieBtn.Enabled = false;
            cookieStatus.ForeColor = Ui.Muted;
            cookieStatus.Text = "Checking...";
            cookieLoading.Visible = true;
            cookieLoading.BringToFront();
            try
            {
                RobloxUser u = await Task.Run(() => RobloxApi.GetAuthenticatedUser(c));
                Result = new Account { UserId = u.Id, Username = u.Name, DisplayName = u.DisplayName, Cookie = c };
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                cookieLoading.Visible = false;
                cookieStatus.ForeColor = Ui.Red;
                cookieStatus.Text = ex.Message;
                cookieBtn.Enabled = true;
            }
        }

        // ================================================================== cleanup

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            Cleanup();
            base.OnFormClosed(e);
        }

        // also runs for a pre-loaded window that was never shown (no FormClosed then)
        protected override void Dispose(bool disposing)
        {
            if (disposing) Cleanup();
            base.Dispose(disposing);
        }

        bool cleaned;
        void Cleanup()
        {
            if (cleaned) return;
            cleaned = true;
            poll.Stop();
            poll.Dispose();
            try { web.Dispose(); } catch { }
        }

        static readonly string BrowserDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MultiRobloxGrid", "SignInBrowser");
        static Task<CoreWebView2Environment> sharedEnv;

        static Task<CoreWebView2Environment> SharedEnvironment()
        {
            if (sharedEnv == null || sharedEnv.IsFaulted)
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(Program.LibDir);
                sharedEnv = CoreWebView2Environment.CreateAsync(null, BrowserDir, new CoreWebView2EnvironmentOptions());
            }
            return sharedEnv;
        }

        /// <summary>Removes everything that could identify or sign in a user. Only the file cache stays.</summary>
        static async Task WipePrivateData(CoreWebView2 core)
        {
            try { core.CookieManager.DeleteAllCookies(); } catch { }
            try
            {
                await core.Profile.ClearBrowsingDataAsync(
                    CoreWebView2BrowsingDataKinds.Cookies | CoreWebView2BrowsingDataKinds.AllDomStorage |
                    CoreWebView2BrowsingDataKinds.BrowsingHistory | CoreWebView2BrowsingDataKinds.GeneralAutofill |
                    CoreWebView2BrowsingDataKinds.PasswordAutosave | CoreWebView2BrowsingDataKinds.DownloadHistory);
            }
            catch { }
        }

        /// <summary>Removes sign-in profiles left behind by a crash.</summary>
        public static void CleanupStaleProfiles()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    DateTime started = System.Diagnostics.Process.GetCurrentProcess().StartTime;
                    foreach (string d in Directory.GetDirectories(Path.GetTempPath(), "MultiRobloxGrid-signin-*"))
                        if (Directory.GetCreationTime(d) < started)
                            try { Directory.Delete(d, true); } catch { }
                }
                catch { }
            });
        }
    }
}
