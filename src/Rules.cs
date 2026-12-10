using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace QuietFence {
internal static class Rules {
    internal const string Begin = "# BEGIN SalmanTSP QuietFence v1";
    internal const string End = "# END SalmanTSP QuietFence v1";
    internal static readonly Encoding Bytes = Encoding.GetEncoding(28591);
    internal static readonly string[] Defaults = (
        "ad.doubleclick.net adclick.g.doubleclick.net googleads.g.doubleclick.net securepubads.g.doubleclick.net " +
        "pubads.g.doubleclick.net stats.g.doubleclick.net cm.g.doubleclick.net pagead2.googlesyndication.com " +
        "tpc.googlesyndication.com partner.googleadservices.com www.googleadservices.com " +
        "adservice.google.com an.yandex.ru adfox.yandex.ru ads.yahoo.com analytics.yahoo.com " +
        "aax.amazon-adsystem.com c.amazon-adsystem.com s.amazon-adsystem.com " +
        "ib.adnxs.com secure.adnxs.com ads.pubmatic.com image2.pubmatic.com " +
        "fastlane.rubiconproject.com pixel.rubiconproject.com bidder.criteo.com static.criteo.net " +
        "gum.criteo.com pagead2.googleadservices.com pixel.tapad.com match.adsrvr.org " +
        "adserver.adtechus.com trc.taboola.com widgets.outbrain.com ads-twitter.com " +
        "analytics.twitter.com static.ads-twitter.com bat.bing.com mc.yandex.ru " +
        "www.google-analytics.com region1.google-analytics.com analytics.google.com").Split(' ');

    internal static string Domain(string value) {
        string s = value.Trim().TrimEnd('.').ToLowerInvariant();
        IPAddress ip;
        if(s.Length>253 || !s.Contains(".") || IPAddress.TryParse(s,out ip) ||
           s.Split('.').Any(p=>!Regex.IsMatch(p,@"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$")) ||
           s.EndsWith(".localhost") || s.EndsWith(".local"))
            throw new InvalidDataException("Некорректное имя домена: "+value);
        return s;
    }

    internal static SortedSet<string> Parse(string text) {
        var result=new SortedSet<string>(StringComparer.Ordinal);
        int n=0;
        foreach(string raw in text.Split('\n')){
            n++; string line=raw.Split('#')[0].Trim();
            if(line=="") continue;
            var parts=Regex.Split(line,@"\s+");
            int first=(parts[0]=="0.0.0.0"||parts[0]=="127.0.0.1"||parts[0]=="::"||parts[0]=="::1")?1:0;
            if((first==0 && parts.Length!=1)||first==parts.Length)throw new InvalidDataException("Проверь строку "+n+". Ожидается домен или блокирующая hosts-запись.");
            foreach(string part in parts.Skip(first)){
                if(first==1 && new[]{"localhost","localhost.localdomain","ip6-localhost","ip6-loopback","broadcasthost"}.Contains(part))continue;
                result.Add(Domain(part));
            }
            if(result.Count>100000) throw new InvalidDataException("Максимум 100 000 доменов.");
        }
        return result;
    }

    internal sealed class Snapshot {
        internal readonly string Outside;
        internal readonly SortedSet<string> Active=new SortedSet<string>();
        internal readonly HashSet<string> Existing=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal Snapshot(string input) {
            if(input.Contains("\0"))throw new InvalidDataException("Кодировка hosts не поддерживается (UTF-16 или двоичные данные).");
            var owned=new Regex(@"(?m)^"+Regex.Escape(Begin)+@"\r?\n(?<body>(?:0\.0\.0\.0 [a-z0-9.-]+\r?\n)*)"+Regex.Escape(End)+@"(?:\r?\n|$)");
            string bom=input.StartsWith("\u00ef\u00bb\u00bf",StringComparison.Ordinal)?input.Substring(0,3):"";
            string data=input.Substring(bom.Length);
            var match=owned.Match(data);
            if(match.Success){
                foreach(string row in match.Groups["body"].Value.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
                    Active.Add(Domain(row.Substring(8)));
                data=data.Remove(match.Index,match.Length);
            }
            if(data.Contains(Begin)||data.Contains(End))throw new InvalidDataException("Секция QuietFence изменена вручную. Проверь маркеры в hosts.");
            Outside=bom+data;
            foreach(string row in data.Split('\n')){
                var bits=Regex.Split(row.Split('#')[0].Trim(),@"\s+");
                foreach(string bit in bits.Skip(1))Existing.Add(bit.TrimEnd('.'));
            }
        }
        internal string Render(IEnumerable<string> domains) {
            var names=new SortedSet<string>(domains.Select(Domain),StringComparer.Ordinal);
            names.ExceptWith(Existing);
            if(names.Count==0)return Outside;
            string nl=Outside.Contains("\n")&&!Outside.Contains("\r\n")?"\n":"\r\n";
            var block=new StringBuilder(Begin).Append(nl);
            foreach(string d in names)block.Append("0.0.0.0 ").Append(d).Append(nl);
            block.Append(End).Append(nl);
            int start=Outside.StartsWith("\u00ef\u00bb\u00bf",StringComparison.Ordinal)?3:0;
            return Outside.Insert(start,block.ToString());
        }
    }
}
}
