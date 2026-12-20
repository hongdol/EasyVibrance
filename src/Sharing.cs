using static EasyVibrance.Locale;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

namespace EasyVibrance
{
    // This wire format deliberately has no executable, display, or key binding fields.
    [DataContract]
    internal sealed class Bundle
    {
        const int Limit = 65536;
        const string Prefix = "EV2.", LegacyPrefix = "EV1.";
        [DataMember(IsRequired=true)] public int version = 2;
        [DataMember(IsRequired=true)] public string game;
        [DataMember(IsRequired=true)] public List<Colors> presets;

        [DataContract]
        public sealed class Colors
        {
            [DataMember(IsRequired=true)] public string name;
            [DataMember(IsRequired=true)] public double brightness;
            [DataMember(IsRequired=true)] public double contrast;
            [DataMember(IsRequired=true)] public double gamma;
            [DataMember(IsRequired=true)] public int saturation;
            [DataMember(EmitDefaultValue=false)] public int? effects;
            public Look Create() => new Look { name=name, brightness=brightness, contrast=contrast,
                gamma=gamma, saturation=saturation, effects=effects, binding=(int)Keys.None };
        }

        public static Bundle From(Game source, bool all)
        {
            IEnumerable<Look> selected = all ? (IEnumerable<Look>)source.presets : new[] { source.Active };
            return new Bundle { game=source.title, presets=selected.Select(p => new Colors {
                name=p.name, brightness=p.brightness, contrast=p.contrast, gamma=p.gamma, saturation=p.saturation, effects=p.Mask
            }).ToList() };
        }

        static bool Safe(string text) => !String.IsNullOrWhiteSpace(text) && text.Length <= 160 &&
            !text.Any(c => char.IsControl(c) || Char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);

        void Validate()
        {
            if ((version != 1 && version != 2) || !Safe(game) || presets == null || presets.Count < 1 || presets.Count > 64)
                throw new InvalidDataException(T("Format"));
            foreach (var p in presets)
                if (p == null || (version==2) != p.effects.HasValue || p.effects<0 || p.effects>Look.AllBits ||
                    !Safe(p.name) || !(p.brightness >= 0 && p.brightness <= 1 &&
                    p.contrast >= 0 && p.contrast <= 1 && p.gamma >= .4 && p.gamma <= 2.8 &&
                    p.saturation >= 0 && p.saturation <= 63))
                    throw new InvalidDataException(T("InvalidColor"));
        }

        public byte[] Serialize()
        {
            Validate();
            using (var buffer = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Bundle)).WriteObject(buffer, this);
                if (buffer.Length > Limit) throw new InvalidDataException(T("TooLarge"));
                return buffer.ToArray();
            }
        }

        static byte[] Bounded(Stream input)
        {
            using (var output = new MemoryStream())
            {
                var bytes = new byte[4096];
                int size;
                while ((size = input.Read(bytes, 0, bytes.Length)) != 0)
                {
                    if (output.Length + size > Limit) throw new InvalidDataException(T("TooLarge"));
                    output.Write(bytes, 0, size);
                }
                return output.ToArray();
            }
        }

        static Bundle Parse(Stream input)
        {
            using (var stream = new MemoryStream(Bounded(input)))
            {
                var bundle = new DataContractJsonSerializer(typeof(Bundle)).ReadObject(stream) as Bundle;
                if (bundle == null) throw new InvalidDataException(T("Empty"));
                bundle.Validate();
                return bundle;
            }
        }

        public static Bundle Read(string path)
        {
            using (var stream = File.OpenRead(path)) return Parse(stream);
        }

        public string Code()
        {
            byte[] bytes = Serialize();
            using (var output = new MemoryStream())
            {
                using (var compressor = new DeflateStream(output, CompressionLevel.Optimal, true))
                    compressor.Write(bytes, 0, bytes.Length);
                return (version==1 ? LegacyPrefix : Prefix) + Convert.ToBase64String(output.ToArray());
            }
        }

        public static Bundle Decode(string code)
        {
            if (code == null || code.Length > Limit * 2) throw new InvalidDataException(T("CodePrefix"));
            code = code.Trim();
            bool legacy = code.StartsWith(LegacyPrefix, StringComparison.Ordinal);
            if (!legacy && !code.StartsWith(Prefix, StringComparison.Ordinal))
                throw new InvalidDataException(T("CodePrefix"));
            using (var data = new MemoryStream(Convert.FromBase64String(code.Trim().Substring(Prefix.Length))))
            using (var zip = new DeflateStream(data, CompressionMode.Decompress))
            {
                var bundle = Parse(zip);
                if ((bundle.version==1)!=legacy) throw new InvalidDataException(T("CodePrefix"));
                return bundle;
            }
        }

        public List<Look> Preview(Game target)
        {
            Validate();
            var names = new HashSet<string>(target.presets.Select(x => x.name.Trim()), StringComparer.OrdinalIgnoreCase);
            var result = new List<Look>();
            foreach (var color in presets)
            {
                Look next = color.Create();
                next.effects = next.Mask;
                string title = next.name.Trim();
                next.name = title;
                for (int n = 2; !names.Add(next.name); n++)
                {
                    var suffix = " (" + n + ")";
                    string stem = title.Length + suffix.Length <= 160 ? title : title.Substring(0, 160 - suffix.Length).TrimEnd();
                    if (char.IsHighSurrogate(stem[stem.Length - 1])) stem = stem.Substring(0, stem.Length - 1);
                    next.name = stem + suffix;
                }
                result.Add(next);
            }
            return result;
        }

        public void Import(Game target)
        {
            var additions = Preview(target);
            int first = target.presets.Count;
            target.presets.AddRange(additions);
            target.selected = first;
        }
    }
}
