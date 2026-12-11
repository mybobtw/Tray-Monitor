using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TrayMonitor
{
    internal static class NetInfo
    {
        public const string NoNetwork = "無可用網路";

        // 取得有效的本機 IPv4：排除 127.x 與 169.254.x.x，優先選擇具備預設閘道且連線中的介面卡
        public static string GetIPv4()
        {
            string fallback = null;
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    bool hasGateway = false;
                    foreach (GatewayIPAddressInformation g in props.GatewayAddresses)
                    {
                        if (g.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !g.Address.Equals(IPAddress.Any))
                        {
                            hasGateway = true;
                            break;
                        }
                    }

                    foreach (UnicastIPAddressInformation u in props.UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string s = u.Address.ToString();
                        if (s.StartsWith("127.") || s.StartsWith("169.254.")) continue;
                        if (hasGateway) return s;
                        if (fallback == null) fallback = s;
                    }
                }
            }
            catch
            {
                // 網路介面查詢失敗時視為無網路
            }
            return fallback;
        }

        public static string GetIPv4OrNone()
        {
            return GetIPv4() ?? NoNetwork;
        }
    }
}
