using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    public sealed class MonitorRule
    {
        public string id, label, preset;
        public bool hdrCompatibility, acmCompatibility;
        internal bool Experimental => hdrCompatibility || acmCompatibility;
        internal MonitorRule Copy() => (MonitorRule)MemberwiseClone();
    }

    // A preset owns its screen selection. References borrow only color values, never another plan.
    public sealed class MonitorPlan
    {
        internal const string Primary = "primary", All = "all", Selected = "selected";
        public string mode = Primary;
        public List<MonitorRule> screens = new List<MonitorRule>();

        internal MonitorPlan Copy() => new MonitorPlan {
            mode = mode, screens = screens.Select(x => x.Copy()).ToList()
        };

        internal static MonitorPlan Legacy(string display)
        {
            if (String.IsNullOrEmpty(display)) return new MonitorPlan();
            return new MonitorPlan { mode = Selected,
                screens = { new MonitorRule { id = display, label = display } } };
        }

        internal void Validate(HashSet<string> names)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if ((mode != Primary && mode != All && mode != Selected) || screens == null ||
                (mode == Selected && screens.Count == 0))
                throw new InvalidDataException(T("BadPlan"));
            foreach (var rule in screens)
            {
                if (rule == null || String.IsNullOrWhiteSpace(rule.id) || !seen.Add(rule.id))
                    throw new InvalidDataException(T("BadPlan"));
                if (rule.preset != null && !names.Contains(rule.preset)) rule.preset = null;
            }
        }

        internal MonitorRule Find(string id)
        {
            foreach (var rule in screens)
                if (String.Equals(rule.id,id,StringComparison.OrdinalIgnoreCase)) return rule;
            return null;
        }

        internal void SetSource(MonitorInfo monitor, string presetName)
        {
            if (mode == Primary) return;
            var rule = Find(monitor.Id);
            if (mode == All && presetName == null && rule?.Experimental != true)
            {
                screens.Remove(rule);
                return;
            }
            if (rule == null)
            {
                if (mode != All) return;
                rule = new MonitorRule { id=monitor.Id, label=monitor.StoredLabel };
                screens.Add(rule);
            }
            rule.preset = presetName;
        }

        // Only explain an option that the selected layout can actually enable.
        // An empty library has no layout yet, so introduce all usable HDR outputs.
        internal static bool NeedsGuide(MonitorInfo display, ColorMode mode, Game game)
        {
            if (mode!=ColorMode.Hdr || !display.HasStableId) return false;
            var plan=game?.Active?.monitors;
            return plan==null || (plan.Resolve(game,display)!=null && plan.Find(display.Id)?.hdrCompatibility!=true);
        }

        // Borrow color values only. Permission belongs to this layout and this display.
        internal Look ForOutput(Game game, MonitorInfo monitor)
        {
            var rule = Find(monitor.Id);
            return Resolve(game, monitor, rule)?.Snapshot(monitor.HasStableId && rule?.hdrCompatibility == true,
                monitor.SinglePanel && rule?.acmCompatibility == true);
        }

        internal Look Resolve(Game game, MonitorInfo monitor) => Resolve(game, monitor, Find(monitor.Id));

        Look Resolve(Game game, MonitorInfo monitor, MonitorRule rule)
        {
            if (mode == Primary) return monitor.Primary ? game.Active : null;
            if (rule == null && mode != All) return null;
            if (rule?.preset!=null)
                foreach (var look in game.presets)
                    if (String.Equals(look.name,rule.preset,StringComparison.OrdinalIgnoreCase)) return look;
            return game.Active;
        }
    }
}
