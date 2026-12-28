using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using YuzerAda.Core.Net;

namespace YuzerAda.App.Services;

/// <summary>Wake-on-LAN paketini yerel ağlara gönderir; açık cihazın MAC adresini öğrenir.</summary>
internal static class WakeSender
{
    private const int Port = 9;

    /// <summary>
    /// Paket her ağ kartından ayrı gönderilir: Windows genel yayını tek karttan çıkarır ve o kart VPN olabilir.
    /// En az bir karttan çıktıysa true.
    /// </summary>
    public static bool Send(string mac)
    {
        var packet = WakeOnLan.Packet(mac);
        var sent = false;
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var own in nic.GetIPProperties().UnicastAddresses)
            {
                if (own.Address.AddressFamily != AddressFamily.InterNetwork || Subnet.Ip(own.Address) is not { } ip) continue;
                try
                {
                    using var client = new UdpClient(new IPEndPoint(own.Address, 0)) { EnableBroadcast = true };
                    client.Send(packet, new IPEndPoint(IPAddress.Broadcast, Port));
                    sent = true;
                    if (own.PrefixLength is > 0 and < 31)
                        client.Send(packet, new IPEndPoint(IPAddress.Parse(Subnet.Text(new Subnet(ip, own.PrefixLength).Broadcast)), Port));
                }
                catch (SocketException)
                {
                    // Bu kart yayın göndermiyor; diğerleri denenir.
                }
            }
        }
        return sent;
    }

    /// <summary>Aynı ağdaki açık cihazın kart adresi; yanıt yoksa null. Birkaç saniye sürebilir.</summary>
    public static Task<string?> FindMacAsync(string ip) => Task.Run(() =>
    {
        var mac = new byte[8];
        var length = (uint)mac.Length;
        var target = BitConverter.ToUInt32(IPAddress.Parse(ip).GetAddressBytes());
        return SendARP(target, 0, mac, ref length) == 0 && length == 6 ? WakeOnLan.Mac(Convert.ToHexString(mac, 0, 6)) : null;
    });

    [DllImport("iphlpapi.dll")]
    private static extern int SendARP(uint target, uint source, byte[] mac, ref uint length);
}
