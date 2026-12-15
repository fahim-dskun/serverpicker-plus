using ServerPickerX.Helpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ServerPickerX.Services.Servers
{
    public static class ServerFlagResolver
    {
        private const string FlagsPrefix = "/Assets/flags/";

        internal static readonly string[] KnownFlagFiles =
        [
            "Alibaba Cloud Beijing - Mobile (China) (pekm).png",
            "Alibaba Cloud Beijing - Telecom (China) (pekt).png",
            "Alibaba Cloud Beijing - Unicom (China) (peku).png",
            "Alibaba Cloud Chengdu - Mobile (China) (ctum).png",
            "Alibaba Cloud Chengdu - Telecom (China) (ctut).png",
            "Alibaba Cloud Chengdu - Unicom (China) (ctuu).png",
            "Alibaba Cloud Shanghai - Mobile (China) (pvgm).png",
            "Alibaba Cloud Shanghai - Telecom (China) (pvgt).png",
            "Alibaba Cloud Shanghai - Unicom (China) (pvgu).png",
            "Alibaba Cloud Shanghai Alicloud - Mobile (China) (pvgm).png",
            "Alibaba Cloud Shanghai Alicloud - Telecom (China) (pvgt).png",
            "Alibaba Cloud Shanghai Alicloud - Unicom (China) (pvgu).png",
            "Amsterdam (Netherlands) (ams).png",
            "Atlanta (Georgia) (atl).png",
            "Buenos Aires (Argentina) (eze).png",
            "Chennai - Ambattur (India) (maa2).png",
            "Chicago (Illinois) (ord).png",
            "China.png",
            "Dallas (Texas) (dfw).png",
            "Dubai (United Arab Emirates) (dxb).png",
            "Frankfurt (Germany) (fra).png",
            "Guam (gum).png",
            "Helsinki (Finland) (hel).png",
            "Hong Kong (hkg).png",
            "India.png",
            "Japan.png",
            "Johannesburg (South Africa) (jnb).png",
            "Lima (Peru) (lim).png",
            "London (England) (lhr).png",
            "Los Angeles (California) (lax).png",
            "Madrid (Spain) (mad).png",
            "Multiplay Amsterdam (Netherlands) (ams4).png",
            "Multiplay Dallas (Texas) (dfw2).png",
            "Multiplay Hong Kong (hkg4).png",
            "Mumbai (India) (bom2).png",
            "New York (jfk).png",
            "Paris (France) (par).png",
            "Perfect World (sha-4) Backbone (Shanghai, China) (shb).png",
            "Perfect World Guangdong 1 (China) (pwg).png",
            "Perfect World Guangdong 2 - Mobile (China) (canm).png",
            "Perfect World Guangdong 2 - Telecom (China) (cant).png",
            "Perfect World Guangdong 2 - Unicom (China) (canu).png",
            "Perfect World Hebei (China) (pwu).png",
            "Perfect World Shanghai - Mobile (China) (sham).png",
            "Perfect World Shanghai - Telecom (China) (shat).png",
            "Perfect World Shanghai - Unicom (China) (shau).png",
            "Perfect World Tianjin (China) (pwj).png",
            "Perfect World Tianjin - Mobile (China) (tsnm).png",
            "Perfect World Tianjin - Telecom (China) (tsnt).png",
            "Perfect World Tianjin - Unicom (China) (tsnu).png",
            "Perfect World Wuhan (China) (pww).png",
            "Perfect World Zhejiang (China) (pwz).png",
            "Santiago (Chile) (scl).png",
            "Sao Paulo (Brazil) (gru).png",
            "Seattle (Washington) (sea).png",
            "Seoul (South Korea) (seo).png",
            "Singapore (sgp).png",
            "Sterling (Virginia) (iad).png",
            "Stockholm (Sweden).png",
            "Stockholm - Bromma (Sweden) (sto2).png",
            "Stockholm - Kista (Sweden) (sto).png",
            "Sydney (Australia) (syd).png",
            "Tencent Guangzhou - Mobile (China) (tgdm).png",
            "Tencent Guangzhou - Telecom (China) (tgdt).png",
            "Tencent Guangzhou - Unicom (China) (tgdu).png",
            "Tokyo Koto City (Japan) (tyo).png",
            "Vienna (Austria) (vie).png",
            "Warsaw (Poland) (waw).png"
        ];

        private static readonly Dictionary<string, string> KnownFilesByName = BuildKnownFilesByName();

        private static readonly Dictionary<string, string> KnownFilesByCode = BuildKnownFilesByCode();

        private static readonly Dictionary<string, string> CodeAliasFiles = new(StringComparer.OrdinalIgnoreCase)
        {
            ["dfra"] = "Frankfurt (Germany) (fra).png",
            ["dfjr"] = "Dubai (United Arab Emirates) (dxb).png",
            ["dlhr"] = "London (England) (lhr).png",
            ["dvie"] = "Vienna (Austria) (vie).png",
            ["dxb"] = "Dubai (United Arab Emirates) (dxb).png",
            ["fra"] = "Frankfurt (Germany) (fra).png",
            ["lhr"] = "London (England) (lhr).png",
            ["vie"] = "Vienna (Austria) (vie).png",
            ["ams4"] = "Amsterdam (Netherlands) (ams).png",
            ["dfw2"] = "Dallas (Texas) (dfw).png",
            ["hkg4"] = "Hong Kong (hkg).png",
            ["sto2"] = "Stockholm - Bromma (Sweden) (sto2).png",
            ["maa2"] = "Chennai - Ambattur (India) (maa2).png",
            ["bom2"] = "Mumbai (India) (bom2).png"
        };

        private static readonly (string Keyword, string FileName)[] LocationKeywordFiles =
        [
            ("Germany", "Frankfurt (Germany) (fra).png"),
            ("Frankfurt", "Frankfurt (Germany) (fra).png"),
            ("UAE", "Dubai (United Arab Emirates) (dxb).png"),
            ("United Arab Emirates", "Dubai (United Arab Emirates) (dxb).png"),
            ("Dubai", "Dubai (United Arab Emirates) (dxb).png"),
            ("Fujairah", "Dubai (United Arab Emirates) (dxb).png"),
            ("England", "London (England) (lhr).png"),
            ("United Kingdom", "London (England) (lhr).png"),
            ("London", "London (England) (lhr).png"),
            ("Austria", "Vienna (Austria) (vie).png"),
            ("Vienna", "Vienna (Austria) (vie).png"),
            ("Netherlands", "Amsterdam (Netherlands) (ams).png"),
            ("Amsterdam", "Amsterdam (Netherlands) (ams).png"),
            ("Sweden", "Stockholm (Sweden).png"),
            ("Stockholm", "Stockholm (Sweden).png"),
            ("Finland", "Helsinki (Finland) (hel).png"),
            ("Helsinki", "Helsinki (Finland) (hel).png"),
            ("France", "Paris (France) (par).png"),
            ("Paris", "Paris (France) (par).png"),
            ("Spain", "Madrid (Spain) (mad).png"),
            ("Madrid", "Madrid (Spain) (mad).png"),
            ("Poland", "Warsaw (Poland) (waw).png"),
            ("Warsaw", "Warsaw (Poland) (waw).png"),
            ("China", "China.png"),
            ("Tencent", "China.png"),
            ("Alibaba", "China.png"),
            ("Perfect World", "China.png"),
            ("Hong Kong", "Hong Kong (hkg).png"),
            ("India", "India.png"),
            ("Mumbai", "Mumbai (India) (bom2).png"),
            ("Chennai", "Chennai - Ambattur (India) (maa2).png"),
            ("Japan", "Japan.png"),
            ("Tokyo", "Tokyo Koto City (Japan) (tyo).png"),
            ("South Korea", "Seoul (South Korea) (seo).png"),
            ("Seoul", "Seoul (South Korea) (seo).png"),
            ("Singapore", "Singapore (sgp).png"),
            ("Australia", "Sydney (Australia) (syd).png"),
            ("Sydney", "Sydney (Australia) (syd).png"),
            ("Guam", "Guam (gum).png"),
            ("South Africa", "Johannesburg (South Africa) (jnb).png"),
            ("Johannesburg", "Johannesburg (South Africa) (jnb).png"),
            ("Argentina", "Buenos Aires (Argentina) (eze).png"),
            ("Buenos Aires", "Buenos Aires (Argentina) (eze).png"),
            ("Brazil", "Sao Paulo (Brazil) (gru).png"),
            ("Sao Paulo", "Sao Paulo (Brazil) (gru).png"),
            ("Chile", "Santiago (Chile) (scl).png"),
            ("Santiago", "Santiago (Chile) (scl).png"),
            ("Peru", "Lima (Peru) (lim).png"),
            ("Lima", "Lima (Peru) (lim).png"),
            ("Washington", "Seattle (Washington) (sea).png"),
            ("Seattle", "Seattle (Washington) (sea).png"),
            ("Virginia", "Sterling (Virginia) (iad).png"),
            ("Sterling", "Sterling (Virginia) (iad).png"),
            ("Illinois", "Chicago (Illinois) (ord).png"),
            ("Chicago", "Chicago (Illinois) (ord).png"),
            ("Georgia", "Atlanta (Georgia) (atl).png"),
            ("Atlanta", "Atlanta (Georgia) (atl).png"),
            ("Texas", "Dallas (Texas) (dfw).png"),
            ("Dallas", "Dallas (Texas) (dfw).png"),
            ("California", "Los Angeles (California) (lax).png"),
            ("Los Angeles", "Los Angeles (California) (lax).png"),
            ("New York", "New York (jfk).png")
        ];

        private static readonly string[] ProviderPrefixes =
        [
            "Datapacket ",
            "Multiplay ",
            "Alibaba Cloud ",
            "Perfect World ",
            "Tencent "
        ];

        public static string ResolveFlagPath(string? serverCode, string? serverDescription, Func<string, bool>? assetExists = null)
        {
            string code = (serverCode ?? string.Empty).Trim();
            string desc = (serverDescription ?? string.Empty).Trim();
            Func<string, bool> exists = assetExists ?? DefaultFlagExists;

            if (!string.IsNullOrEmpty(desc) && !string.IsNullOrEmpty(code))
            {
                string exactPath = $"{FlagsPrefix}{desc} ({code}).png";
                if (TryCanonicalFlagPath(exactPath, exists, out string? resolved))
                {
                    return resolved!;
                }
            }

            if (!string.IsNullOrEmpty(desc))
            {
                string exactDescOnly = $"{FlagsPrefix}{desc}.png";
                if (TryCanonicalFlagPath(exactDescOnly, exists, out string? resolved))
                {
                    return resolved!;
                }
            }

            if (!string.IsNullOrEmpty(code) &&
                CodeAliasFiles.TryGetValue(code, out string? aliasFile) &&
                TryCanonicalFlagPath(FlagsPrefix + aliasFile, exists, out string? resolvedAlias))
            {
                return resolvedAlias!;
            }

            if (!string.IsNullOrEmpty(desc))
            {
                string? strippedDesc = StripProviderPrefix(desc);
                if (!string.IsNullOrEmpty(strippedDesc))
                {
                    string[] candidateCodes = code.Length > 1
                        ? [code, code[1..]]
                        : string.IsNullOrEmpty(code) ? [] : [code];

                    foreach (string candidateCode in candidateCodes)
                    {
                        string strippedPath = $"{FlagsPrefix}{strippedDesc} ({candidateCode}).png";
                        if (TryCanonicalFlagPath(strippedPath, exists, out string? resolvedStripped))
                        {
                            return resolvedStripped!;
                        }
                    }

                    if (TryCanonicalFlagPath($"{FlagsPrefix}{strippedDesc}.png", exists, out string? resolvedPlain))
                    {
                        return resolvedPlain!;
                    }
                }
            }

            if (!string.IsNullOrEmpty(code) &&
                KnownFilesByCode.TryGetValue(code, out string? codeMatchedFile) &&
                TryCanonicalFlagPath(FlagsPrefix + codeMatchedFile, exists, out string? resolvedCode))
            {
                return resolvedCode!;
            }

            if (!string.IsNullOrEmpty(desc))
            {
                foreach ((string keyword, string fileName) in LocationKeywordFiles)
                {
                    if (desc.Contains(keyword, StringComparison.OrdinalIgnoreCase) &&
                        TryCanonicalFlagPath(FlagsPrefix + fileName, exists, out string? resolvedKeyword))
                    {
                        return resolvedKeyword!;
                    }
                }
            }

            return string.Empty;
        }

        public static string ResolveClusterFlagPath(string clusterKeyword, Func<string, bool>? assetExists = null)
        {
            return ResolveFlagPath(string.Empty, clusterKeyword, assetExists);
        }

        private static string? StripProviderPrefix(string description)
        {
            foreach (string prefix in ProviderPrefixes)
            {
                if (description.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return description[prefix.Length..].Trim();
                }
            }

            return null;
        }

        private static bool TryCanonicalFlagPath(string candidatePath, Func<string, bool> exists, out string? resolvedPath)
        {
            string fileName = Path.GetFileName(candidatePath);
            if (KnownFilesByName.TryGetValue(fileName, out string? canonicalFileName))
            {
                string canonicalPath = FlagsPrefix + canonicalFileName;
                if (exists(canonicalPath))
                {
                    resolvedPath = canonicalPath;
                    return true;
                }
            }

            if (exists(candidatePath))
            {
                resolvedPath = candidatePath;
                return true;
            }

            resolvedPath = null;
            return false;
        }

        private static bool DefaultFlagExists(string flagPath)
        {
            string fileName = Path.GetFileName(flagPath);
            return KnownFilesByName.ContainsKey(fileName) || ResourceHelper.ResourceExists(flagPath);
        }

        private static Dictionary<string, string> BuildKnownFilesByName()
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in KnownFlagFiles)
            {
                dict[file] = file;
            }
            return dict;
        }

        private static Dictionary<string, string> BuildKnownFilesByCode()
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in KnownFlagFiles)
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                int open = stem.LastIndexOf('(');
                int close = stem.LastIndexOf(')');
                if (open >= 0 && close == stem.Length - 1 && close > open + 1)
                {
                    string code = stem[(open + 1)..close].Trim();
                    dict.TryAdd(code, file);
                }
            }
            return dict;
        }
    }
}
