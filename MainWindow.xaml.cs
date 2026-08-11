using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using MaterialDesignThemes.Wpf;

namespace SupportDashboard
{
    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _timer;
        private long _lastBytesReceived;

        private readonly ObservableCollection<double> _ramData = new();
        private readonly ObservableCollection<double> _cpuData = new();
        private readonly ObservableCollection<double> _netData = new();

        public ISeries[] ResourceSeries { get; set; }
        public ISeries[] NetworkSeries { get; set; }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr tokenHandle, uint tokenInformationClass, out uint tokenInformation, uint tokenInformationLength, out uint returnLength);

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;

            ResourceSeries = new ISeries[]
            {
                new LineSeries<double> { Values = _ramData, Name = "RAM (%)", GeometrySize = 0, Fill = null },
                new LineSeries<double> { Values = _cpuData, Name = "CPU (%)", GeometrySize = 0, Fill = null }
            };
            NetworkSeries = new ISeries[]
            {
                new LineSeries<double> { Values = _netData, Name = "Download (MBit/s)", GeometrySize = 0, Fill = null }
            };

            LoadStaticAndAsyncData();
            LoadDevices();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += UpdateMetrics;
            _timer.Start();
        }

        private void ToggleTheme_Click(object sender, RoutedEventArgs e)
        {
            var paletteHelper = new PaletteHelper();
            var theme = paletteHelper.GetTheme();
            theme.SetBaseTheme(theme.GetBaseTheme() == BaseTheme.Dark ? BaseTheme.Light : BaseTheme.Dark);
            paletteHelper.SetTheme(theme);
        }

        private async void LoadStaticAndAsyncData()
        {
            TxtOs.Text = $"OS: {Environment.OSVersion}";
            TxtHost.Text = $"Hostname: {Environment.MachineName}";

            try
            {
                DriveInfo driveC = new("C");
                TxtStorage.Text = $"Speicherplatz (C:): {driveC.AvailableFreeSpace / 1024.0 / 1024 / 1024:F2} GB frei von {driveC.TotalSize / 1024.0 / 1024 / 1024:F2} GB";
            }
            catch { TxtStorage.Text = "Speicherplatz (C:): Zugriff verweigert"; }

            TxtUser.Text = $"Nutzer: {Environment.UserName}";
            bool isAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            TxtAdmin.Text = $"Admin-Rechte: {(isAdmin ? "Ja" : "Nein")}";

            string localIp = Dns.GetHostEntry(Dns.GetHostName()).AddressList
                .FirstOrDefault(ip => ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.ToString() ?? "Keine";
            TxtLocalIp.Text = $"Lokale IP: {localIp}";

            try
            {
                using ManagementObjectSearcher searcher = new(@"root\SecurityCenter2", "SELECT * FROM AntivirusProduct");
                var av = searcher.Get().Cast<ManagementBaseObject>().FirstOrDefault();
                TxtAv.Text = $"Antivirus: {(av != null ? av["displayName"]?.ToString() : "Windows Defender / Keines")}";
            }
            catch { TxtAv.Text = "Antivirus: Keine WMI-Rechte"; }

            TxtWanIp.Text = $"Öffentliche IP: {await GetWanIpAsync()}";
            TxtPing.Text = $"Ping (8.8.8.8): {await GetPingAsync()} ms";
            TxtUpdate.Text = $"Letztes Windows Update: {await GetLastUpdateAsync()}";
        }

        private void UpdateMetrics(object? sender, EventArgs e)
        {
            TimeSpan uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
            TxtUptime.Text = $"Uptime: {uptime.Days} Tage, {uptime.Hours:D2}:{uptime.Minutes:D2}:{uptime.Seconds:D2}";

            double ramUsedPercent = 0, cpuLoad = 0;
            
            using (ManagementObjectSearcher searcher = new("SELECT FreePhysicalMemory, TotalVisibleMemorySize FROM Win32_OperatingSystem"))
            {
                foreach (ManagementBaseObject mo in searcher.Get())
                {
                    double total = Convert.ToDouble(mo["TotalVisibleMemorySize"]);
                    double free = Convert.ToDouble(mo["FreePhysicalMemory"]);
                    ramUsedPercent = (total - free) / total * 100;
                }
            }

            using (ManagementObjectSearcher searcher = new("SELECT LoadPercentage FROM Win32_Processor"))
            {
                foreach (ManagementBaseObject mo in searcher.Get())
                {
                    cpuLoad = Convert.ToDouble(mo["LoadPercentage"]);
                    break; 
                }
            }

            TxtRamCpu.Text = $"Auslastung: RAM ({ramUsedPercent:F1}%) | CPU ({cpuLoad:F1}%)";
            AddDataToChart(_ramData, ramUsedPercent);
            AddDataToChart(_cpuData, cpuLoad);

            long currentBytes = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.OperationalStatus == OperationalStatus.Up)
                .Sum(ni => ni.GetIPv4Statistics().BytesReceived);

            if (_lastBytesReceived > 0)
            {
                double mbps = (currentBytes - _lastBytesReceived) * 8.0 / 1000000.0;
                TxtNetGraph.Text = $"Netzwerk Download: {mbps:F2} MBit/s";
                AddDataToChart(_netData, mbps);
            }
            _lastBytesReceived = currentBytes;

            CheckHelloCloudStatus();
        }

        private void CheckHelloCloudStatus()
        {
            var hcProcess = Process.GetProcessesByName("HelloCloud").FirstOrDefault();
            if (hcProcess != null)
            {
                bool isHcAdmin = IsProcessElevated(hcProcess);
                TxtHelloCloud.Text = $"HelloCloud.exe: Läuft {(isHcAdmin ? "(als Admin)" : "(nicht als Admin)")}";
                TxtHelloCloud.Foreground = Brushes.Green;
            }
            else
            {
                TxtHelloCloud.Text = "HelloCloud.exe: Läuft nicht";
                TxtHelloCloud.Foreground = Brushes.Red;
            }
        }

        private static bool IsProcessElevated(Process process)
        {
            try
            {
                if (OpenProcessToken(process.Handle, 0x0008, out IntPtr tokenHandle))
                {
                    GetTokenInformation(tokenHandle, 20, out uint isElevated, 4, out _);
                    return isElevated != 0;
                }
                return false;
            }
            catch { return true; }
        }

        private static void AddDataToChart(ObservableCollection<double> collection, double value)
        {
            collection.Add(value);
            if (collection.Count > 60) collection.RemoveAt(0);
        }

        private static async Task<string> GetWanIpAsync()
        {
            try
            {
                using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(3) };
                return await client.GetStringAsync("https://api.ipify.org");
            }
            catch { return "Fehler/Offline"; }
        }

        private static async Task<string> GetPingAsync()
        {
            try
            {
                Ping pingSender = new();
                PingReply reply = await pingSender.SendPingAsync("8.8.8.8", 2000);
                return reply.Status == IPStatus.Success ? reply.RoundtripTime.ToString() : "Fehler";
            }
            catch { return "Fehler"; }
        }

        private static async Task<string> GetLastUpdateAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    using ManagementObjectSearcher searcher = new("SELECT InstalledOn FROM Win32_QuickFixEngineering");
                    var dates = new List<DateTime>();
                    foreach (ManagementBaseObject mo in searcher.Get())
                    {
                        if (DateTime.TryParse(mo["InstalledOn"]?.ToString(), out DateTime dt))
                            dates.Add(dt);
                    }
                    return dates.Count > 0 ? dates.Max().ToString("dd.MM.yyyy") : "Unbekannt";
                }
                catch { return "Zugriff verweigert"; }
            });
        }

        private void LoadDevices()
        {
            var devices = new List<dynamic>();
            string query = "SELECT DeviceName, DeviceClass, DriverVersion, DriverDate FROM Win32_PnPSignedDriver WHERE DeviceClass = 'Image' OR DeviceClass = 'Printer' OR DeviceClass = 'MTD' OR DeviceClass = 'SmartCardReader'";

            try
            {
                using ManagementObjectSearcher searcher = new(query);
                foreach (ManagementBaseObject obj in searcher.Get())
                {
                    string? dateStr = obj["DriverDate"]?.ToString();
                    string parsedDate = dateStr?.Length >= 8 ? $"{dateStr[..4]}-{dateStr[4..6]}-{dateStr[6..8]}" : "Unbekannt";

                    devices.Add(new
                    {
                        Gerät = obj["DeviceName"]?.ToString() ?? "Unbekannt",
                        Typ = obj["DeviceClass"]?.ToString() ?? "Unbekannt",
                        Version = obj["DriverVersion"]?.ToString() ?? "-",
                        TreiberDatum = parsedDate
                    });
                }
                
                if (devices.Count == 0)
                {
                    GridDevices.ItemsSource = null;
                    TxtNoDevices.Visibility = Visibility.Visible;
                }
                else
                {
                    GridDevices.ItemsSource = devices;
                    TxtNoDevices.Visibility = Visibility.Collapsed;
                }
            }
            catch { TxtNoDevices.Visibility = Visibility.Visible; }
        }
    }
}