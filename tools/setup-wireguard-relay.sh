#!/usr/bin/env bash
# Dedicated Ubuntu VM only. One peer. No traffic capture, analytics or key output.
set -euo pipefail
umask 077
[[ $EUID == 0 && $# == 2 ]] || { echo "Usage: sudo bash $0 PUBLIC_IPV4 APP_ID" >&2; exit 2; }
case "$2" in 730|1422450|3065800|2073850) ;; *) exit 2 ;; esac
python3 -c 'import sys,ipaddress; assert ipaddress.IPv4Address(sys.argv[1]).is_global' "$1"
conf=/etc/wireguard/spprelay.conf
client=/root/serverpicker.conf
[[ ! -e $conf && ! -e $client && ! -e /sys/class/net/spprelay ]] || { echo "Existing relay or client file. Aborting."; exit 1; }
apt-get update -qq
apt-get install -y wireguard-tools iptables ca-certificates
# Fail closed if Valve is unavailable. Never widen a relay address into a subnet.
targets=$(python3 - "$2" <<'PY'
import ipaddress,json,sys,urllib.request
url = "https://api.steampowered.com/ISteamApps/GetSDRConfig/v1/?appid=" + sys.argv[1]
with urllib.request.urlopen(url, timeout=12) as r:
    if r.url != url: raise SystemExit("Unexpected redirect")
    addresses = {ipaddress.IPv4Address(item["ipv4"]) for pop in json.load(r)["pops"].values()
                 for item in pop.get("relays", []) if item.get("ipv4")}
if not addresses or not all(a.is_global and not a.is_multicast for a in addresses): raise SystemExit("Invalid catalog")
print(",".join(str(a) + "/32" for a in sorted(addresses)))
PY
)
wan=$(ip -4 route show default | awk 'NR==1 {print $5}')
[[ $wan =~ ^[a-zA-Z0-9_.-]+$ ]] || exit 1
server_key=$(wg genkey)
client_key=$(wg genkey)
install -d -m 700 /etc/wireguard
cat > "$conf" <<EOF
[Interface]
Address = 10.78.45.1/30
ListenPort = 51820
PrivateKey = $server_key
MTU = 1380
PostUp = iptables -I INPUT -i %i -j DROP
PostUp = iptables -I FORWARD -i %i -j DROP
PostUp = iptables -I FORWARD -i %i -o $wan -s 10.78.45.2/32 -d $targets -j ACCEPT
PostUp = iptables -I FORWARD -o %i -m conntrack --ctstate ESTABLISHED,RELATED -j ACCEPT
PostUp = iptables -t nat -A POSTROUTING -s 10.78.45.2/32 -o $wan -j MASQUERADE
PostDown = iptables -D INPUT -i %i -j DROP
PostDown = iptables -D FORWARD -i %i -o $wan -s 10.78.45.2/32 -d $targets -j ACCEPT
PostDown = iptables -D FORWARD -i %i -j DROP
PostDown = iptables -D FORWARD -o %i -m conntrack --ctstate ESTABLISHED,RELATED -j ACCEPT
PostDown = iptables -t nat -D POSTROUTING -s 10.78.45.2/32 -o $wan -j MASQUERADE
[Peer]
PublicKey = $(wg pubkey <<< "$client_key")
AllowedIPs = 10.78.45.2/32
EOF
cat > "$client" <<EOF
[Interface]
Address = 10.78.45.2/32
PrivateKey = $client_key
MTU = 1380
[Peer]
PublicKey = $(wg pubkey <<< "$server_key")
Endpoint = $1:51820
AllowedIPs = $targets
EOF
cat > /etc/sysctl.d/95-spprelay.conf <<EOF
net.ipv4.ip_forward=1
net.core.rmem_max=4194304
net.core.wmem_max=4194304
EOF
sysctl -p /etc/sysctl.d/95-spprelay.conf
systemctl enable --now wg-quick@spprelay
echo "Allow UDP 51820 from your client in the VM firewall. Transfer $client privately."
