using static EasyVibrance.Locale;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace EasyVibrance
{
    public sealed class Look
    {
        public string name = T("Default");
        public double brightness = .5, contrast = .5, gamma = 1;
        public int saturation = 0;
        // Bits 0..3 select brightness, contrast, gamma and saturation respectively.
        // Missing flags identify old profiles and EV1. An explicit zero means all off.
        public int? effects;
        internal const int CurveBits = 7, ColorBit = 8, AllBits = 15;
        internal int Mask => effects ?? ((brightness != .5 ? 1 : 0) | (contrast != .5 ? 2 : 0) |
            (gamma != 1 ? 4 : 0) | (saturation != 0 ? ColorBit : 0));
        internal bool Uses(int index) => (Mask & (1 << index)) != 0;
        internal void Use(int index, bool enabled)
        {
            effects = enabled ? Mask | (1 << index) : Mask & ~(1 << index);
        }

        // Driver writes use only the captured scalar values.
        internal bool AllowHdr, AllowAcm;
        // Display worker snapshots retain the source identity only for the
        // previous readback label. Never serialize it or use it for writes.
        internal Look Source;
        internal bool Matches(Look look) => Source == look && look != null && Mask == look.Mask &&
            (!Uses(0) || brightness == look.brightness) && (!Uses(1) || contrast == look.contrast) &&
            (!Uses(2) || gamma == look.gamma) && (!Uses(3) || saturation == look.saturation);
        internal Look Snapshot(bool allowHdr = false, bool allowAcm = false) => new Look {
            Source = this,
            AllowHdr = allowHdr, AllowAcm = allowAcm,
            effects = Mask, brightness = Uses(0) ? brightness : .5, contrast = Uses(1) ? contrast : .5,
            gamma = Uses(2) ? gamma : 1, saturation = Uses(3) ? saturation : 0
        };
        public int? binding;
        public MonitorPlan monitors = new MonitorPlan();

        [ScriptIgnore] public Keys Shortcut => (Keys)(binding ?? 0);

        public Look Duplicate(string title, Keys key) => new Look {
            name = title, brightness = brightness, contrast = contrast, gamma = gamma,
            saturation = saturation, effects = Mask, binding = (int)key, monitors = monitors.Copy()
        };
    }

    public sealed class Game
    {
        public string title, process, executable;
        public List<Look> presets = new List<Look>();
        public int selected;
        [ScriptIgnore] public Look Active => presets[selected];

        public static string Identify(string value)
        {
            var id = Path.GetFileName((value ?? "").Trim().Trim('"'));
            if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                id = id.Remove(id.Length - 4);
            if (String.IsNullOrWhiteSpace(id) || id.TrimEnd(' ', '.').Length != id.Length ||
                id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException(T("BadProcess"));
            return id;
        }

        public static string Product(string path)
        {
            if (File.Exists(path))
            {
                try
                {
                    string product = FileVersionInfo.GetVersionInfo(path).ProductName;
                    if (!String.IsNullOrWhiteSpace(product)) return product.Trim();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                    e is System.ComponentModel.Win32Exception) { }
            }
            return null;
        }

        public void FillDetails()
        {
            string known = null;
            if (process.Equals("EscapeFromTarkov", StringComparison.OrdinalIgnoreCase))
                known = "Escape from Tarkov";
            if (process.Equals("EscapeFromTarkovArena", StringComparison.OrdinalIgnoreCase))
                known = "Escape from Tarkov Arena";
            if (known != null && !File.Exists(executable))
            {
                var path = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "Battlestate Games", known, process + ".exe");
                if (File.Exists(path)) executable = path;
            }
            if (String.IsNullOrWhiteSpace(title)) title = known ?? Product(executable) ?? process;
        }

        public void Assign(Look target, Keys key)
        {
            if (!KeyChord.Valid(key)) throw new ArgumentException(T("BadKey"));
            if (key != Keys.None && presets.Any(p => p != target && p.Shortcut == key))
                throw new ArgumentException(T("DuplicateKey"));
            target.binding = (int)key;
        }

        void UpdateSources(string oldName, string newName)
        {
            foreach (var rule in presets.SelectMany(p => p.monitors.screens))
                if (String.Equals(rule.preset, oldName, StringComparison.OrdinalIgnoreCase)) rule.preset = newName;
        }

        internal void DeletePreset()
        {
            if (presets.Count <= 1) return;
            UpdateSources(Active.name, null);
            presets.RemoveAt(selected);
            selected = Math.Min(selected, presets.Count - 1);
        }

        internal string SuggestedName(string stem,int limit)
        {
            for (int number=1; ;number++)
            {
                string suffix=number==1 ? "" : " ("+number+")";
                int length=Math.Min(stem.Length,limit-suffix.Length);
                if (length>0 && Char.IsHighSurrogate(stem[length-1])) length--;
                string label=stem.Substring(0,length).TrimEnd()+suffix;
                if (!HasPresetName(label)) return label;
            }
        }

        internal bool HasPresetName(string label) =>
            presets.Any(p=>String.Equals(label.Trim(),p.name,StringComparison.OrdinalIgnoreCase));

        internal Keys NextPresetKey()
        {
            var key=KeyChord.Default(presets.Count);
            return presets.Any(p=>p.Shortcut==key) ? Keys.None : key;
        }

        internal void AddPreset(string title, Look source=null)
        {
            var label=(title ?? "").Trim();
            if (label.Length==0 || HasPresetName(label)) throw new ArgumentException(T("BadName"));
            var key=NextPresetKey();
            presets.Add(source!=null ? source.Duplicate(label,key) : new Look { name=label, effects=0, binding=(int)key });
            selected=presets.Count-1;
        }

        // Prepare the whole copy before changing the destination. Monitor rules
        // only borrow colors, so even cyclic references need just one level.
        internal List<Look> PlanCopy(Game source,Look original,string title)
        {
            if (source==this || !source.presets.Contains(original)) throw new ArgumentException(T("ChooseGame"));
            string label=(title ?? "").Trim();
            if (label.Length==0 || label.Length>80 || HasPresetName(label)) throw new ArgumentException(T("BadName"));
            var copy=original.Duplicate(label,NextPresetKey());
            var additions=new List<Look> { copy };
            var names=new Game { presets=new List<Look>(presets) { copy } };
            var borrowed=new Dictionary<Look,string>();
            foreach (var rule in copy.monitors.screens)
            {
                // Borrow the layout without opting another game into experimental modes.
                rule.hdrCompatibility=rule.acmCompatibility=false;
                if (rule.preset==null) continue;
                var colors=source.presets.Find(p=>String.Equals(p.name,rule.preset,StringComparison.OrdinalIgnoreCase));
                if (colors==null || colors==original) { rule.preset=null; continue; }
                if (!borrowed.TryGetValue(colors,out var local))
                {
                    local=names.SuggestedName(colors.name.Trim(),80);
                    var extra=colors.Duplicate(local,Keys.None);
                    extra.monitors=new MonitorPlan();
                    names.presets.Add(extra);
                    additions.Add(extra);
                    borrowed.Add(colors,local);
                }
                rule.preset=local;
            }
            return additions;
        }

        public void NamePreset(string title, bool duplicate)
        {
            if (duplicate) { AddPreset(title,Active); return; }
            var label=(title ?? "").Trim();
            if (label.Length==0 || presets.Any(p=>p!=Active && String.Equals(label,p.name,StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(T("BadName"));
            UpdateSources(Active.name,label);
            Active.name=label;
        }

        public void Initialize(string legacyDisplay = null)
        {
            process = Identify(process);
            FillDetails();
            if (presets == null || selected < 0 || selected >= presets.Count)
                throw new InvalidDataException(T("BadPresets"));
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var shortcuts = new HashSet<Keys>();
            for (int i = 0; i < presets.Count; i++)
            {
                var p = presets[i];
                if (p == null || String.IsNullOrWhiteSpace(p.name) || !names.Add(p.name.Trim()) ||
                    !(p.brightness >= -1 && p.brightness <= 1 && p.contrast >= -1 && p.contrast <= 1 &&
                    p.gamma >= .4 && p.gamma <= 2.8 && p.saturation >= 0 && p.saturation <= 63))
                    throw new InvalidDataException(T("BadValues"));
                // Older files allowed negative slider values. The display curve always clamped them to zero.
                p.brightness = Math.Max(0, p.brightness);
                p.contrast = Math.Max(0, p.contrast);
                if (p.Mask < 0 || p.Mask > Look.AllBits) throw new InvalidDataException(T("BadValues"));
                // Validate in one pass, without dereferencing later, unvalidated presets.
                var key = p.binding.HasValue ? p.Shortcut : KeyChord.Default(i);
                if (!KeyChord.Valid(key)) throw new ArgumentException(T("BadKey"));
                if (key != Keys.None && !shortcuts.Add(key)) throw new ArgumentException(T("DuplicateKey"));
                p.binding = (int)key;
            }
            foreach (var p in presets)
            {
                if (!String.IsNullOrEmpty(legacyDisplay)) p.monitors = MonitorPlan.Legacy(legacyDisplay);
                if (p.monitors == null) throw new InvalidDataException(T("BadPlan"));
                p.monitors.Validate(names);
            }
        }
    }

    public sealed class Library
    {
        public List<Game> games = new List<Game>();
        readonly List<Look> legacy = new List<Look>();
        string backupSource;
        internal bool NeedsReview => legacy.Count != 0;
        internal void FinishMigration(bool forceDefaults)
        {
            if (forceDefaults) foreach (var p in legacy) p.effects = Look.AllBits;
            legacy.Clear();
        }
        public int selectedGame;
        public string display;
        public string language = "ko";
        public bool autoApply = true, autoUpdates = true;
        public string deferredUpdate;
        public bool hideHdrGuide, hideColorGuide;
        public bool minimizeOnStart, hotkeys = true;
        public bool darkMode, hideChannels, skipKeyTour;
        public Dictionary<string,int> appKeys;
        [ScriptIgnore] public Game Current => games.Count == 0 ? null : games[selectedGame];

        public Game Match(string id)
        {
            if (id!=null)
                foreach (var game in games)
                    if (String.Equals(id,game.process,StringComparison.OrdinalIgnoreCase)) return game;
            return null;
        }

        public void Configure(Game game, string title, string source)
        {
            string process = Game.Identify(source);
            if (games.Any(g => g != game && string.Equals(g.process, process, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(T("ProcessUsed"));
            string file = source.Trim().Trim('"');
            if (Path.IsPathRooted(file))
            {
                if (!file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                    throw new ArgumentException(T("BadPath"));
                file = Path.GetFullPath(file);
            }
            else file = null;
            if (game == null)
            {
                game = new Game();
                game.presets.Add(new Look { binding = (int)KeyChord.Default(0), effects = 0 });
                games.Add(game);
            }
            game.title = title?.Trim();
            game.executable = file;
            game.process = process;
            game.FillDetails();
            selectedGame = games.IndexOf(game);
        }

        internal void RemoveCurrent()
        {
            if (Current == null) return;
            games.RemoveAt(selectedGame);
            selectedGame = Math.Max(0, Math.Min(selectedGame, games.Count - 1));
        }

        public static Library Open(string path)
        {
            if (!File.Exists(path)) return new Library();
            var json = new JavaScriptSerializer();
            string raw = File.ReadAllText(path);
            // An explicitly empty list is valid. A missing games property still signals a bad profile.
            var fields = json.Deserialize<Dictionary<string,object>>(raw);
            if (fields == null || !fields.ContainsKey("games")) throw new InvalidDataException(T("BadGames"));
            var data = json.ConvertToType<Library>(fields);
            if (data.games == null || data.games.Contains(null) || data.selectedGame < 0 ||
                data.selectedGame >= Math.Max(1, data.games.Count))
                throw new InvalidDataException(T("BadGames"));
            data.language = Locale.Normalize(data.language);
            foreach (Game g in data.games) g.Initialize(data.display);
            data.display = null; // Old profiles used one global display for all presets.
            foreach (var look in data.games.SelectMany(g => g.presets).Where(p => !p.effects.HasValue))
            {
                data.backupSource = path;
                if ((look.Mask & Look.CurveBits)==0 || !look.Uses(3)) data.legacy.Add(look);
                look.effects = look.Mask;
            }
            if (data.games.GroupBy(g => g.process, StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1))
                throw new InvalidDataException(T("DuplicateProcess"));
            return data;
        }

        public void Write(string path)
        {
            if (backupSource != null)
            {
                string backup = path + ".before-effects.bak";
                if (!File.Exists(backup)) File.Copy(backupSource, backup);
                backupSource = null;
            }
            var pending = path + ".new";
            File.WriteAllText(pending, new JavaScriptSerializer().Serialize(this));
            if (File.Exists(path)) File.Replace(pending, path, path + ".bak");
            else File.Move(pending, path);
        }
    }
}
