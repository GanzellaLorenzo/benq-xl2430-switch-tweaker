using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

class Program
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
    }

    [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr h, out uint n);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr h, uint n, [Out] PHYSICAL_MONITOR[] a);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(IntPtr h);
    [DllImport("dxva2.dll")] static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr h, byte code, out uint type, out uint cur, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetVCPFeature(IntPtr h, byte code, uint val);

    const byte VCP_MODE = 0xDC;
    const byte VCP_INSTANT = 0xD5;
    const byte VCP_BLUR = 0x4D;
    const byte VCP_AREA = 0x4E;
    const byte VCP_INTENSITY = 0x4F;
    const byte VCP_AMA = 0xF0;
    const byte VCP_DISPMODE = 0x86;
    const byte VCP_GAMMA = 0x72;
    const byte VCP_BRIGHT = 0x10;
    const byte VCP_VIBRANCE = 0x89;
    const byte VCP_SHARP = 0x87;
    const byte VCP_CONTRAST = 0x12;
    const byte VCP_BLACKEQ = 0x7A;
    const byte VCP_RGAIN = 0x16;
    const byte VCP_GGAIN = 0x18;
    const byte VCP_BGAIN = 0x1A;

    static IntPtr h = IntPtr.Zero;

    // 115 Hz VT 1500 HT 2001 — 345 MHz, RGB 8 bpc, Instant ON.
    // Teto a 115 Hz: Area + (26-Intensity) ≤ 52. Game 48/24=50 ok, Medio 48/22=52
    // no limite, Daily 48/20=54 estoura e apaga backlight, então Daily é 46/20.
    // Valorant portado do XL2546K (ZOWIE Valorant Mode): Black eQ 4, Vibrance 13,
    // Sharp 8, Gamma 5, Color Temp R89 G94 B94, Bright 80, Contrast 53.
    static readonly string[] Names    = { "Game", "Medio", "Daily", "Leitura", "Valorant", "Valorant+", "Valorant M", "Valorant+ M", "Daily Valorant", "Daily Valorant+" };
    static readonly uint[]   Blur     = { 1, 1, 1, 0, 1, 1, 1, 1, 1, 1 };
    static readonly uint[]   Bright   = { 100, 100, 100, 50, 80, 100, 80, 100, 80, 100 };
    static readonly uint[]   Vibrance = { 10, 10, 10, 9, 13, 13, 13, 13, 13, 13 };
    static readonly uint[]   Intens   = { 24, 22, 20, 0, 24, 24, 22, 22, 20, 20 };
    static readonly uint[]   Areas    = { 48, 48, 46, 0, 48, 48, 48, 48, 46, 46 };
    static readonly uint[]   BlackEQ  = { 0, 0, 0, 0, 4, 8, 4, 8, 4, 8 };
    static readonly uint[]   Sharps   = { 0, 0, 0, 0, 8, 8, 8, 8, 8, 8 };
    static readonly uint[]   Contrasts= { 0, 0, 0, 0, 53, 53, 53, 53, 53, 53 };
    static readonly uint[]   RGain    = { 0, 0, 0, 0, 89, 95, 89, 95, 89, 95 };
    static readonly uint[]   GGain    = { 0, 0, 0, 0, 94, 100, 94, 100, 94, 100 };
    static readonly uint[]   BGain    = { 0, 0, 0, 0, 94, 99, 94, 99, 94, 99 };

    static IntPtr Open()
    {
        IntPtr m = MonitorFromWindow(GetDesktopWindow(), 1);
        uint n;
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) return IntPtr.Zero;
        var a = new PHYSICAL_MONITOR[n];
        if (!GetPhysicalMonitorsFromHMONITOR(m, n, a)) return IntPtr.Zero;
        for (uint i = 1; i < n; i++) DestroyPhysicalMonitor(a[i].hPhysicalMonitor);
        return a[0].hPhysicalMonitor;
    }

    static bool Read(IntPtr mon, byte code, out uint cur)
    {
        uint t, mx;
        return GetVCPFeatureAndVCPFeatureReply(mon, code, out t, out cur, out mx);
    }

    static bool ReadStable(IntPtr mon, byte code, out uint cur)
    {
        uint a, b;
        cur = 0;
        if (!Read(mon, code, out a)) return false;
        Thread.Sleep(150);
        if (!Read(mon, code, out b)) return false;
        if (a != b) return false;
        cur = a;
        return true;
    }

    static bool SetVerified(IntPtr mon, byte code, uint want)
    {
        for (int i = 0; i < 5; i++)
        {
            uint cur;
            if (ReadStable(mon, code, out cur) && cur == want) return true;
            SetVCPFeature(mon, code, want);
            Thread.Sleep(320);
        }
        uint last;
        return ReadStable(mon, code, out last) && last == want;
    }

    static string Label(int i)
    {
        if (i == 3) return "Leitura  ·  blur off  ·  50 de brilho";
        if (i == 4) return "Valorant  ·  0,32 ms  ·  Black eQ 4";
        if (i == 5) return "Valorant+  ·  0,32 ms  ·  Black eQ 8";
        if (i == 6) return "Valorant M  ·  0,65 ms  ·  Black eQ 4";
        if (i == 7) return "Valorant+ M  ·  0,65 ms  ·  Black eQ 8";
        if (i == 8) return "Daily Valorant  ·  0,97 ms  ·  Black eQ 4";
        if (i == 9) return "Daily Valorant+  ·  0,97 ms  ·  Black eQ 8";
        // Persistência a 115 Hz VT 1500: 0,32 / 0,65 / 0,97 ms
        string[] p = { "0,32 ms", "0,65 ms", "0,97 ms" };
        return Names[i] + "  ·  " + p[i];
    }

    static string Status(IntPtr mon)
    {
        uint mode, area, intens, inst, blur, bright;
        Read(mon, VCP_MODE, out mode);
        Read(mon, VCP_AREA, out area);
        Read(mon, VCP_INTENSITY, out intens);
        Read(mon, VCP_INSTANT, out inst);
        Read(mon, VCP_BLUR, out blur);
        Read(mon, VCP_BRIGHT, out bright);

        string which = "custom";
        if (blur == 0 && bright == Bright[3]) which = "Leitura";
        else
            for (int i = 0; i < Names.Length; i++)
                if (Intens[i] > 0 && area == Areas[i] && intens == Intens[i]) which = Names[i];

        return string.Format("Modo {0} · Area {1} · Intensity {2} · Brilho {3} · Blur {4} · Instant {5}\r\nPerfil: {6}",
            mode == 0 ? "Standard" : "PRESET " + mode, area, intens, bright,
            blur == 1 ? "ON" : "OFF", inst == 1 ? "ON" : "OFF", which);
    }

    static void Main()
    {
        h = Open();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Form1());
    }

    public class Form1 : Form
    {
        Label status;
        Label result;

        public Form1()
        {
            Text = "XL2430";
            ClientSize = new Size(540, 540);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(24, 24, 27);
            ForeColor = Color.Gainsboro;

            var title = new Label();
            title.Text = "Perfil do monitor";
            title.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            title.ForeColor = Color.White;
            title.SetBounds(16, 12, 300, 24);
            Controls.Add(title);

            status = new Label();
            status.Font = new Font("Consolas", 9f);
            status.ForeColor = Color.Silver;
            status.SetBounds(16, 40, 510, 42);
            Controls.Add(status);

            for (int i = 0; i < Names.Length; i++)
            {
                int idx = i;
                var b = new Button();
                b.Text = Label(i);
                b.Font = new Font("Segoe UI", 9.5f);
                b.SetBounds(16, 92 + i * 38, 508, 32);
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 70);
                b.BackColor = Color.FromArgb(39, 39, 42);
                b.ForeColor = Color.White;
                b.Click += (s, e) => Apply(idx);
                Controls.Add(b);
            }

            result = new Label();
            result.Font = new Font("Segoe UI", 9f);
            result.ForeColor = Color.Silver;
            result.SetBounds(16, 480, 508, 20);
            Controls.Add(result);

            var restore = new Button();
            restore.Text = "Restaurar Standard (escreve 0xDC, pode travar)";
            restore.Font = new Font("Segoe UI", 8f);
            restore.SetBounds(16, 500, 508, 22);
            restore.FlatStyle = FlatStyle.Flat;
            restore.FlatAppearance.BorderColor = Color.FromArgb(63, 63, 70);
            restore.BackColor = Color.FromArgb(39, 39, 42);
            restore.ForeColor = Color.Silver;
            restore.Click += (s, e) => Restore();
            Controls.Add(restore);

            Refresh_Status();
        }

        void Refresh_Status()
        {
            if (h == IntPtr.Zero) h = Open();
            status.Text = h == IntPtr.Zero
                ? "monitor nao encontrado (DDC/CI desligado?)"
                : Status(h);
        }

        void Apply(int idx)
        {
            if (h == IntPtr.Zero) { result.Text = "monitor nao encontrado"; return; }

            Enabled = false;
            result.Text = "aplicando " + Names[idx] + "...";

            var t = new Thread(() =>
            {
                uint mode;
                string msg;
                if (Read(h, VCP_MODE, out mode) && mode != 0)
                {
                    msg = "monitor esta no preset " + mode + " - segure Return 8s no puck antes";
                }
                else
                {
                    bool ok = true;
                    // Ordem: strobe primeiro, imagem depois.
                    ok &= SetVerified(h, VCP_BLUR, Blur[idx]);
                    if (Intens[idx] > 0)
                    {
                        SetVerified(h, VCP_AREA, Areas[idx]);
                        ok &= SetVerified(h, VCP_INTENSITY, Intens[idx]);
                    }
                    ok &= SetVerified(h, VCP_BRIGHT, Bright[idx]);
                    ok &= SetVerified(h, VCP_VIBRANCE, Vibrance[idx]);

                    // Gamma depende do refresh, nao do strobing: a 115 Hz o painel
                    // perde gamma e o preset 5 (160) compensa. Vale para os quatro
                    // perfis, inclusive o Leitura com blur off - antes ele ficava
                    // com o gamma 3 que o app do Mac deixa, e saia lavado.
                    SetVerified(h, VCP_GAMMA, 160);

                    // Cores Valorant: só os perfis Valorant mexem nesses VCPs.
                    if (BlackEQ[idx] > 0) ok &= SetVerified(h, VCP_BLACKEQ, BlackEQ[idx]);
                    if (Sharps[idx] > 0) ok &= SetVerified(h, VCP_SHARP, Sharps[idx]);
                    if (Contrasts[idx] > 0) ok &= SetVerified(h, VCP_CONTRAST, Contrasts[idx]);
                    if (RGain[idx] > 0) {
                        ok &= SetVerified(h, VCP_RGAIN, RGain[idx]);
                        ok &= SetVerified(h, VCP_GGAIN, GGain[idx]);
                        ok &= SetVerified(h, VCP_BGAIN, BGain[idx]);
                    }

                    if (Blur[idx] == 1)
                    {
                        SetVerified(h, VCP_AMA, 1);
                        SetVerified(h, VCP_DISPMODE, 2);
                    }

                    msg = ok ? Names[idx] + " aplicado" : "alguma escrita nao confirmou";
                }

                Invoke((Action)(() =>
                {
                    Enabled = true;
                    result.Text = msg;
                    Refresh_Status();
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        void Restore()
        {
            if (h == IntPtr.Zero) { result.Text = "monitor nao encontrado"; return; }

            var r = MessageBox.Show(
                "Isso escreve 0xDC = 0 (volta ao Standard).\r\n\r\n" +
                "Nesse monitor essa escrita pode travar o scanout e deixar a imagem dupla.\r\n" +
                "O caminho seguro e segurar Return por 8 s no S-Switch.\r\n\r\nContinuar?",
                "Restaurar Standard", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

            if (r != DialogResult.Yes) return;

            Enabled = false;
            result.Text = "restaurando...";

            var t = new Thread(() =>
            {
                SetVCPFeature(h, VCP_MODE, 0);
                Thread.Sleep(1200);
                SetVCPFeature(h, VCP_BLUR, 1);
                SetVerified(h, VCP_AREA, 48);
                SetVerified(h, VCP_INTENSITY, 20);
                SetVerified(h, VCP_BRIGHT, 100);
                SetVerified(h, VCP_VIBRANCE, 10);
                Invoke((Action)(() =>
                {
                    Enabled = true;
                    result.Text = "Standard restaurado";
                    Refresh_Status();
                }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}
