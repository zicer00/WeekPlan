using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("WeekPlan")]
[assembly: AssemblyProduct("WeekPlan")]
[assembly: AssemblyDescription("WeekPlan · 个人待办")]

internal sealed class WeekPlan : Form
{
    const string AppId = "WeekPlan.Clean.Desktop";
    const string Folder = "WeekPlanClean";
    const string Host = "weekplan-clean.example";
    const string InitialCheck = "state.tasks.length===0 && !document.querySelector('.event')";
    const string Page = "https://" + Host + "/index.html";
    static readonly string DataRoot = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Folder);
    static readonly string Version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
    static readonly string TestReport = Path.Combine(DataRoot, "self-test.txt");
    static readonly uint ActivateMessage = RegisterWindowMessage(AppId + ".Activate");
    readonly WebView2 web = new WebView2();
    readonly LaunchPanel launch = new LaunchPanel();
    readonly bool testing;
    readonly System.Windows.Forms.Timer timeout = new System.Windows.Forms.Timer();
    int testPhase;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr handle, uint message, IntPtr w, IntPtr l);

    [STAThread]
    static int Main(string[] args)
    {
        bool test = args.Length == 1 && args[0] == "--self-test";
        Directory.CreateDirectory(DataRoot);
        bool first;
        using (var instance = new Mutex(true, @"Local\" + AppId + (test ? ".Test" : ""), out first))
        {
            if (!first) {
                if (!test) PostMessage(new IntPtr(0xffff), ActivateMessage, IntPtr.Zero, IntPtr.Zero);
                return test ? 2 : 0;
            }
            SetCurrentProcessExplicitAppUserModelID(AppId);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (test) Environment.ExitCode = 1;
            using (var form = new WeekPlan(test)) Application.Run(form);
            return Environment.ExitCode;
        }
    }

    WeekPlan(bool test)
    {
        testing = test;
        Text = "WeekPlan（空白版）";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        var area = Screen.PrimaryScreen.WorkingArea;
        Size = new Size(Math.Min(area.Width, 1440), Math.Min(area.Height, 960));
        MinimumSize = new Size(640, 460);
        if (test) { ShowInTaskbar = false; Opacity = 0; }
        else WindowState = FormWindowState.Maximized;
        web.Dock = DockStyle.Fill;
        BackColor = web.DefaultBackgroundColor = launch.BackColor;
        Controls.Add(web);
        Controls.Add(launch);
        launch.BringToFront();
        launch.Finished += ShowCalendar;
        Shown += Start;
        FormClosed += delegate { timeout.Dispose(); };
    }

    async void ShowCalendar()
    {
        try {
            if (launch.FadeInCalendar) {
                await web.ExecuteScriptAsync(
                    "if(!matchMedia('(prefers-reduced-motion: reduce)').matches)" +
                    " document.body.animate([{opacity:0},{opacity:1}],{duration:165,easing:'ease-out'});");
            }
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        finally {
            if (!IsDisposed) {
                launch.Dispose();
                web.Focus();
            }
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!launch.IsDisposed && keyData == Keys.Escape) {
            launch.Skip();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void WndProc(ref Message m)
    {
        if (!testing && m.Msg == ActivateMessage) {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            web.Focus();
            return;
        }
        base.WndProc(ref m);
    }

    async void Start(object sender, EventArgs e)
    {
        try {
            launch.Begin();
            if (testing) {
                timeout.Interval = 30000;
                timeout.Tick += delegate { Fail("WebView2 startup timeout"); };
                timeout.Start();
            }
            string profile = Path.Combine(DataRoot, testing ? "TestProfile" : "Profile");
            var env = await CoreWebView2Environment.CreateAsync(null, profile);
            if (IsDisposed) return;
            await web.EnsureCoreWebView2Async(env);
            if (IsDisposed) return;
            var core = web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;
            web.AllowExternalDrop = false;
            core.SetVirtualHostNameToFolderMapping(Host,
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web"),
                CoreWebView2HostResourceAccessKind.Deny);
            core.NewWindowRequested += (s, a) => a.Handled = true;
            core.NavigationStarting += (s, a) => {
                if (a.Uri != Page && !a.Uri.StartsWith("blob:https://" + Host + "/"))
                    a.Cancel = true;
            };
            core.DownloadStarting += SaveBackup;
            core.NavigationCompleted += Loaded;
            await core.AddScriptToExecuteOnDocumentCreatedAsync("window.weekPlanVersion='" + Version + "';");
            if (!IsDisposed) core.Navigate(Page);
        }
        catch (Exception ex) {
            Fail("无法启动 WeekPlan，请确认已安装 Microsoft Edge WebView2 运行时。\n" + ex.Message);
        }
    }

    void SaveBackup(object sender, CoreWebView2DownloadStartingEventArgs e)
    {
        if (!e.DownloadOperation.Uri.StartsWith("blob:https://" + Host + "/")) {
            e.Cancel = true;
            return;
        }
        var wait = e.GetDeferral();
        // Run the native dialog after the WebView callback has returned.
        BeginInvoke(new Action(delegate {
            try {
                using (var dialog = new SaveFileDialog {
                    Filter = "JSON 备份 (*.json)|*.json", DefaultExt = "json",
                    FileName = "WeekPlan-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json",
                    Title = "导出 WeekPlan 备份", OverwritePrompt = true
                }) {
                    if (dialog.ShowDialog(this) == DialogResult.OK) e.ResultFilePath = dialog.FileName;
                    else e.Cancel = true;
                }
            }
            finally { wait.Complete(); }
        }));
    }

    async void Loaded(object sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (IsDisposed) return;
        if (!e.IsSuccess) { Fail("无法加载 WeekPlan 页面。\n" + e.WebErrorStatus); return; }
        try {
            string ready = await web.ExecuteScriptAsync(
                "document.querySelectorAll('.column').length===7 && !!window.weekPlanVersion && document.title==='WeekPlan' && document.querySelector('.brand').textContent.trim()==='WeekPlan'");
            if (IsDisposed) return;
            if (ready != "true") { Fail("页面未正常启动，请重新安装 WeekPlan。"); return; }
            if (!launch.IsDisposed) {
                var dark = await web.ExecuteScriptAsync("document.documentElement.classList.contains('dark')");
                if (IsDisposed) return;
                launch.CalendarReady(dark == "true");
                if (testing) {
                    for (int i=0; i<100 && !launch.IsDisposed; i++)
                        await System.Threading.Tasks.Task.Delay(25);
                    if (!launch.IsDisposed) { Fail("Startup animation did not finish."); return; }
                }
            }
            if (!testing) return;
            // Test only the isolated profile, never the live profile.
            if (testPhase++ == 0) {
                var result = await web.ExecuteScriptAsync(@"(()=>{
                    if(!(" + InitialCheck + @") || !document.querySelector('#week').textContent)return false;
                    if($('settings').textContent.trim()!=='开始使用')return false;
                    $('settings').click();
                    if(!$('preferences').open||$('preferences').querySelector('h2').textContent!=='开始使用')return false;
                    if(!$('import')||!$('export')||!$('firstHour'))return false;
                    $('preferences').querySelector('[data-close]').click();
                    const before=key(first);
                    $('next').click();
                    if(before===key(first))return false;
                    $('newTask').click(); $('name').value='cancel';
                    $('taskForm').querySelector('footer [data-close]').click();
                    if($('editor').open||state.tasks.some(t=>t.title==='cancel'))return false;
                    $('newTask').click(); $('name').value='WeekPlan test';
                    $('taskForm').requestSubmit();
                    const task=state.tasks.find(t=>t.title==='WeekPlan test');
                    if(!task)return false;
                    edit(task);$('name').value='unsaved';
                    $('taskForm').querySelector('footer [data-close]').click();
                    return !$('editor').open && task.title==='WeekPlan test';
                })()");
                if (result != "true") { Fail("Task creation failed: " + result); return; }
                web.Reload();
            } else {
                var result = await web.ExecuteScriptAsync(@"(()=>{
                    const task=state.tasks.find(t=>t.title==='WeekPlan test');
                    if(!task)return false;
                    go(parse(task.date));
                    if(!document.querySelector('.event'))return false;
                    return save({tasks:[]});
                })()");
                if (result != "true") { Fail("Persistence test failed: " + result); return; }
                File.WriteAllText(TestReport, "PASS " + Version + " " + DateTime.Now.ToString("s"));
                Environment.ExitCode = 0;
                Close();
            }
        }
        catch (Exception ex) { Fail(ex.Message); }
    }

    void Fail(string message)
    {
        if (IsDisposed) return;
        timeout.Stop();
        Environment.ExitCode = 1;
        if (testing) File.WriteAllText(TestReport, "FAIL " + message);
        else MessageBox.Show(this, message, "WeekPlan", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Close();
    }
}
