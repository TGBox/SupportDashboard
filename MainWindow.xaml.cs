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
    public class AvInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }

    public class FirewallRuleInfo
    {
        public string RuleName { get; set; } = string.Empty;
        public string Direction { get; set; } = string.Empty;
        public string Protocol { get; set; } = string.Empty;
        public string Ports { get; set; } = string.Empty;
    }

    public class PortStatusInfo
    {
        public int Port { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Protocol { get; set; } = "TCP";
        public string Status { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
    }

    public partial class MainWindow : Window
    {
        private readonly DispatcherTimer _timer;
        private long _lastBytesReceived;
        private readonly List<DeviceInfo> _devicesList = new();

        private readonly ObservableCollection<double> _ramData = new();
        private readonly ObservableCollection<double> _cpuData = new();
        private readonly ObservableCollection<double> _netData = new();

        public ISeries[] ResourceSeries { get; set; }
        public ISeries[] NetworkSeries { get; set; }

        private static readonly Brush StatusGreen = (SolidColorBrush)new BrushConverter().ConvertFrom("#4CAF50")!;
        private static readonly Brush StatusRed = (SolidColorBrush)new BrushConverter().ConvertFrom("#F44336")!;
        private static readonly Brush StatusOrange = (SolidColorBrush)new BrushConverter().ConvertFrom("#FF9800")!;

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

        private void BtnExportPdf_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"SupportReport_{DateTime.Now:yyyy-MM-dd_HHmmss}.pdf",
                    DefaultExt = ".pdf",
                    Filter = "PDF Dokument (*.pdf)|*.pdf"
                };

                if (dialog.ShowDialog() == true)
                {
                    var reportData = new DashboardReportData
                    {
                        OsInfo = TxtOs.Text,
                        Hostname = TxtHost.Text,
                        StorageInfo = TxtStorage.Text,
                        UserInfo = TxtUser.Text,
                        AdminInfo = TxtAdmin.Text,
                        UptimeInfo = TxtUptime.Text,
                        WindowsUpdateInfo = TxtUpdate.Text,
                        LocalIp = TxtLocalIp.Text,
                        WanIp = TxtWanIp.Text,
                        PingInfo = TxtPing.Text,
                        AntivirusSummary = TxtAv.Text,
                        FirewallSummary = TxtFirewall.Text,
                        HelloCloudStatus = TxtHelloCloud.Text,
                        AvProducts = (GridAvProducts.ItemsSource as List<AvInfo>) ?? new List<AvInfo>(),
                        BlockedRules = (GridBlockedRules.ItemsSource as List<FirewallRuleInfo>) ?? new List<FirewallRuleInfo>(),
                        SupportPorts = (GridStandardPorts.ItemsSource as List<PortStatusInfo>) ?? new List<PortStatusInfo>(),
                        Devices = _devicesList
                    };

                    PdfExporter.GeneratePdf(dialog.FileName, reportData);

                    var result = MessageBox.Show($"PDF-Bericht erfolgreich gespeichert unter:\n{dialog.FileName}\n\nMöchten Sie die Datei jetzt öffnen?",
                        "PDF Export Erfolgreich", MessageBoxButton.YesNo, MessageBoxImage.Information);

                    if (result == MessageBoxResult.Yes)
                    {
                        Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Fehler beim Erstellen des PDF-Berichts:\n{ex.Message}", "Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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

            LoadAntivirusInfo();
            LoadFirewallAndPortInfo();

            TxtWanIp.Text = $"Öffentliche IP: {await GetWanIpAsync()}";
            TxtPing.Text = $"Ping (8.8.8.8): {await GetPingAsync()} ms";
            TxtUpdate.Text = $"Letztes Windows Update: {await GetLastUpdateAsync()}";
        }

        private void LoadAntivirusInfo()
        {
            var avList = GetInstalledAntivirus();

            if (avList.Count == 0)
            {
                TxtAv.Text = "Antivirus: Keines erkannt";
                TxtAv.Foreground = StatusRed;
                GridAvProducts.ItemsSource = null;
                TxtNoAv.Visibility = Visibility.Visible;
            }
            else
            {
                GridAvProducts.ItemsSource = avList;
                TxtNoAv.Visibility = Visibility.Collapsed;

                var activeAv = avList.FirstOrDefault(a => a.IsActive);
                if (activeAv != null)
                {
                    TxtAv.Text = $"Antivirus: {activeAv.Name} ({activeAv.Status})";
                    TxtAv.Foreground = StatusGreen;
                }
                else
                {
                    TxtAv.Text = $"Antivirus: {avList[0].Name} (Inaktiv)";
                    TxtAv.Foreground = StatusOrange;
                }
            }
        }

        private List<AvInfo> GetInstalledAntivirus()
        {
            var list = new List<AvInfo>();

            try
            {
                using ManagementObjectSearcher searcher = new(@"root\SecurityCenter2", "SELECT * FROM AntivirusProduct");
                foreach (ManagementBaseObject mo in searcher.Get())
                {
                    string name = mo["displayName"]?.ToString() ?? "Unbekanntes AV";
                    uint state = 0;
                    if (mo["productState"] != null && uint.TryParse(mo["productState"].ToString(), out uint parsedState))
                    {
                        state = parsedState;
                    }

                    bool isActive = (state & 0x1000) != 0 || (state & 0x010000) != 0 || ((state >> 8) & 0x10) != 0;

                    list.Add(new AvInfo
                    {
                        Name = name,
                        IsActive = isActive,
                        Status = isActive ? "Aktiv (Echtzeitschutz An)" : "Inaktiv / Ausgeschaltet"
                    });
                }
            }
            catch
            {
                // Fallback for Windows Server / WMI restriction
            }

            if (list.Count == 0)
            {
                try
                {
                    using ManagementObjectSearcher defenderSearcher = new(@"root\Microsoft\Windows\Defender", "SELECT RealTimeProtectionEnabled FROM MSFT_MpComputerStatus");
                    foreach (ManagementBaseObject mo in defenderSearcher.Get())
                    {
                        bool rt = Convert.ToBoolean(mo["RealTimeProtectionEnabled"]);
                        list.Add(new AvInfo { Name = "Windows Defender", IsActive = rt, Status = rt ? "Aktiv (Echtzeitschutz An)" : "Inaktiv" });
                        break;
                    }
                }
                catch
                {
                    bool isDefenderProc = Process.GetProcessesByName("MsMpEng").Length > 0;
                    list.Add(new AvInfo
                    {
                        Name = "Windows Defender",
                        IsActive = isDefenderProc,
                        Status = isDefenderProc ? "Aktiv (Dienst läuft)" : "Unbekannt / Rechte fehlen"
                    });
                }
            }

            return list;
        }

        private void LoadFirewallAndPortInfo()
        {
            var (summary, blockedRules) = GetFirewallAndBlockedRules();
            TxtFwProfiles.Text = $"Firewall-Profil-Status: {summary}";
            TxtFirewall.Text = $"Firewall: {summary}";

            if (blockedRules.Count == 0)
            {
                GridBlockedRules.ItemsSource = null;
                TxtNoBlockedRules.Visibility = Visibility.Visible;
            }
            else
            {
                GridBlockedRules.ItemsSource = blockedRules;
                TxtNoBlockedRules.Visibility = Visibility.Collapsed;
            }

            HashSet<int> listeningTcpPorts = new();
            try
            {
                var tcpListeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                foreach (var endpoint in tcpListeners)
                {
                    listeningTcpPorts.Add(endpoint.Port);
                }
            }
            catch { }

            var standardPortsToTest = new (int port, string desc, string proto)[]
            {
                (80, "HTTP Web-Server", "TCP"),
                (443, "HTTPS Web-Server", "TCP"),
                (3389, "RDP Remote Desktop", "TCP"),
                (445, "SMB Dateifreigabe", "TCP"),
                (135, "RPC Endpoint Mapper", "TCP"),
                (139, "NetBIOS Session Service", "TCP"),
                (21, "FTP Dateiübertragung", "TCP"),
                (22, "SSH Fernwartung", "TCP"),
                (53, "DNS Name Service", "UDP/TCP"),
                (8080, "Web-Proxy / HelloCloud", "TCP"),
                (1433, "MSSQL Datenbank", "TCP"),
                (3306, "MySQL Datenbank", "TCP")
            };

            var portStatusList = new List<PortStatusInfo>();
            foreach (var p in standardPortsToTest)
            {
                var blockingRule = blockedRules.FirstOrDefault(r => IsPortInRange(r.Ports, p.port));
                bool isListening = listeningTcpPorts.Contains(p.port);

                string status;
                string details;

                if (blockingRule != null)
                {
                    status = "Gesperrt (Firewall)";
                    details = $"Blockiert durch '{blockingRule.RuleName}' ({blockingRule.Direction})";
                }
                else if (isListening)
                {
                    status = "In Benutzung";
                    details = "Lokaler Dienst lauscht auf Port";
                }
                else
                {
                    status = "Frei / Offen";
                    details = "Keine Blockregel aktiv";
                }

                portStatusList.Add(new PortStatusInfo
                {
                    Port = p.port,
                    Description = p.desc,
                    Protocol = p.proto,
                    Status = status,
                    Details = details
                });
            }

            GridStandardPorts.ItemsSource = portStatusList;
        }

        private (string profileSummary, List<FirewallRuleInfo> blockedRules) GetFirewallAndBlockedRules()
        {
            var rules = new List<FirewallRuleInfo>();
            string summary = "Status unbekannt";

            try
            {
                Type? fwType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
                if (fwType != null)
                {
                    dynamic fwPolicy = Activator.CreateInstance(fwType)!;
                    bool domain = fwPolicy.FirewallEnabled(1);
                    bool privateFw = fwPolicy.FirewallEnabled(2);
                    bool publicFw = fwPolicy.FirewallEnabled(4);

                    summary = $"Domain: {(domain ? "Aktiv" : "Aus")},\nPrivat: {(privateFw ? "Aktiv" : "Aus")},\nÖffentlich: {(publicFw ? "Aktiv" : "Aus")}";

                    foreach (dynamic rule in fwPolicy.Rules)
                    {
                        if (rule.Enabled && rule.Action == 0) // Action 0 == Block
                        {
                            string localPorts = rule.LocalPorts?.ToString() ?? "";
                            string name = rule.Name?.ToString() ?? "Unbenannte Regel";
                            int dir = Convert.ToInt32(rule.Direction);
                            int proto = Convert.ToInt32(rule.Protocol);

                            string dirStr = dir == 1 ? "Eingehend" : (dir == 2 ? "Ausgehend" : "Beide");
                            string protoStr = proto == 6 ? "TCP" : (proto == 17 ? "UDP" : "Alle");

                            if (!string.IsNullOrWhiteSpace(localPorts))
                            {
                                rules.Add(new FirewallRuleInfo
                                {
                                    RuleName = name,
                                    Direction = dirStr,
                                    Protocol = protoStr,
                                    Ports = localPorts
                                });
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                summary = $"Eingeschränkt ({ex.Message})";
            }

            return (summary, rules);
        }

        private static bool IsPortInRange(string? portSpec, int targetPort)
        {
            if (string.IsNullOrWhiteSpace(portSpec)) return false;
            if (portSpec.Trim() == "*") return true;

            string[] parts = portSpec.Split(',');
            foreach (var part in parts)
            {
                string p = part.Trim();
                if (int.TryParse(p, out int singlePort) && singlePort == targetPort) return true;
                if (p.Contains('-'))
                {
                    var rangeParts = p.Split('-');
                    if (rangeParts.Length == 2 && int.TryParse(rangeParts[0], out int minPort) && int.TryParse(rangeParts[1], out int maxPort))
                    {
                        if (targetPort >= minPort && targetPort <= maxPort) return true;
                    }
                }
            }
            return false;
        }

        private void BtnCheckPort_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(TxtCheckPort.Text.Trim(), out int port) || port < 1 || port > 65535)
            {
                TxtCheckPortResult.Text = "Fehler: Ungültige Portnummer (1 - 65535 eingeben).";
                TxtCheckPortResult.Foreground = StatusRed;
                return;
            }

            var (_, blockedRules) = GetFirewallAndBlockedRules();
            var blockingRule = blockedRules.FirstOrDefault(r => IsPortInRange(r.Ports, port));

            bool isListening = false;
            try
            {
                isListening = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(l => l.Port == port);
            }
            catch { }

            if (blockingRule != null)
            {
                TxtCheckPortResult.Text = $"Port {port} ist GESPERRT durch Firewall-Regel '{blockingRule.RuleName}' ({blockingRule.Direction}, {blockingRule.Protocol}).";
                TxtCheckPortResult.Foreground = StatusRed;
            }
            else if (isListening)
            {
                TxtCheckPortResult.Text = $"Port {port} ist OFFEN & IN BENUTZUNG (Ein lokaler Dienst lauscht).";
                TxtCheckPortResult.Foreground = StatusOrange;
            }
            else
            {
                TxtCheckPortResult.Text = $"Port {port} ist FREI (Keine Firewall-Sperrregel & kein lauschender Dienst).";
                TxtCheckPortResult.Foreground = StatusGreen;
            }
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
                TxtHelloCloud.Foreground = StatusGreen;
            }
            else
            {
                TxtHelloCloud.Text = "HelloCloud.exe: Läuft nicht";
                TxtHelloCloud.Foreground = StatusRed;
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
            _devicesList.Clear();
            string query = "SELECT DeviceName, DeviceClass, DriverVersion, DriverDate FROM Win32_PnPSignedDriver WHERE DeviceClass = 'Image' OR DeviceClass = 'Printer' OR DeviceClass = 'MTD' OR DeviceClass = 'SmartCardReader'";

            try
            {
                using ManagementObjectSearcher searcher = new(query);
                foreach (ManagementBaseObject obj in searcher.Get())
                {
                    string? dateStr = obj["DriverDate"]?.ToString();
                    string parsedDate = dateStr?.Length >= 8 ? $"{dateStr[..4]}-{dateStr[4..6]}-{dateStr[6..8]}" : "Unbekannt";
                    string name = obj["DeviceName"]?.ToString() ?? "Unbekannt";
                    string type = obj["DeviceClass"]?.ToString() ?? "Unbekannt";
                    string version = obj["DriverVersion"]?.ToString() ?? "-";

                    devices.Add(new
                    {
                        Gerät = name,
                        Typ = type,
                        Version = version,
                        TreiberDatum = parsedDate
                    });

                    _devicesList.Add(new DeviceInfo
                    {
                        Name = name,
                        Type = type,
                        DriverVersion = version,
                        DriverDate = parsedDate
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