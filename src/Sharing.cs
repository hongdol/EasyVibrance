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
        const string Prefix = "EV1.";
        [DataMember(IsRequired=true)] public int version = 1;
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
            public Look Create() => new Look { name=name, brightness=brightness, contrast=contrast,
                gamma=gamma, saturation=saturation, binding=(int)Keys.None };
        }

        public static Bundle From(Game source, bool all)
        {
            IEnumerable<Look> selected = all ? (IEnumerable<Look>)source.presets : new[] { source.Active };
            return new Bundle { game=source.title, presets=selected.Select(p => new Colors {
                name=p.name, brightness=p.brightness, contrast=p.contrast, gamma=p.gamma, saturation=p.saturation
            }).ToList() };
        }

        static bool Safe(string text) => !String.IsNullOrWhiteSpace(text) && text.Length <= 160 &&
            !text.Any(c => char.IsControl(c) || Char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format);

        void Validate()
        {
            if (version != 1 || !Safe(game) || presets == null || presets.Count < 1 || presets.Count > 64)
                throw new InvalidDataException("지원하지 않는 형식입니다. 한 번에 1~64개를 공유할 수 있습니다.");
            foreach (var p in presets)
                if (p == null || !Safe(p.name) || !(p.brightness >= 0 && p.brightness <= 1 &&
                    p.contrast >= 0 && p.contrast <= 1 && p.gamma >= .4 && p.gamma <= 2.8 &&
                    p.saturation >= 0 && p.saturation <= 63))
                    throw new InvalidDataException("프리셋 이름 또는 색상값이 잘못되었습니다.");
        }

        public byte[] Serialize()
        {
            Validate();
            using (var buffer = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Bundle)).WriteObject(buffer, this);
                if (buffer.Length > Limit) throw new InvalidDataException("64KB를 초과했습니다.");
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
                    if (output.Length + size > Limit) throw new InvalidDataException("64KB를 초과했습니다.");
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
                if (bundle == null) throw new InvalidDataException("프리셋이 비어 있습니다.");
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
                return Prefix + Convert.ToBase64String(output.ToArray());
            }
        }

        public static Bundle Decode(string code)
        {
            if (code == null || code.Length > Limit * 2 || !code.Trim().StartsWith(Prefix, StringComparison.Ordinal))
                throw new InvalidDataException("EV1. 으로 시작하는 공유 코드를 확인하세요.");
            using (var data = new MemoryStream(Convert.FromBase64String(code.Trim().Substring(Prefix.Length))))
            using (var zip = new DeflateStream(data, CompressionMode.Decompress)) return Parse(zip);
        }

        public List<Look> Preview(Game target)
        {
            Validate();
            var names = new HashSet<string>(target.presets.Select(x => x.name.Trim()), StringComparer.OrdinalIgnoreCase);
            var result = new List<Look>();
            foreach (var color in presets)
            {
                Look next = color.Create();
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
