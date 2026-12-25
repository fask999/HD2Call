using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace HD2Call
{
    public enum ListeningState
    {
        Ready,
        WaitingDouble,
        PausedManual,
        PausedFullScreen,
        PausedProcess,
        PausedModal,
        Practice
    }

    public class Category
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Color { get; set; }
        public string Prefix { get; set; }

        public Category()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = Prefix = "";
            Color = "#7CA5DE";
        }
    }

    public class Entry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Group { get; set; }
        public string Code { get; set; }
        public string Kind { get; set; }
        public string Target { get; set; }
        public string IconPath { get; set; }
        public string Note { get; set; }
        public string Arguments { get; set; }
        public string WorkingDir { get; set; }
        public bool NewInstance { get; set; }
        public string ScriptShell { get; set; }
        public bool Silent { get; set; }

        public Entry()
        {
            Id = Guid.NewGuid().ToString("N");
            Name = Group = Code = Target = Note = IconPath = Arguments = WorkingDir = "";
            Kind = "app";
            ScriptShell = "powershell";
            Silent = true;
        }
    }

    public class Preferences
    {
        public int Trigger { get; set; }
        public int Modifiers { get; set; }
        public string Mode { get; set; }
        public string Animation { get; set; }
        public bool AutoStart { get; set; }
        public bool PauseInFullScreen { get; set; }
        public string OverlayPosition { get; set; }
        public bool ToggleExistingWindow { get; set; }
        public string DirectionKeys { get; set; }
        public string OverlayMonitor { get; set; }
        public string GlassPreset { get; set; }
        public List<string> PauseProcesses { get; set; }
        public double? WindowWidth { get; set; }
        public double? WindowHeight { get; set; }
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public bool WindowMaximized { get; set; }
        public Preferences()
        {
            Trigger = 0xA5;
            Mode = "hold";
            Animation = "fade";
            PauseInFullScreen = true;
            OverlayPosition = "top-left";
            ToggleExistingWindow = true;
            DirectionKeys = "wasd";
            OverlayMonitor = "foreground";
            GlassPreset = "smoke";
            PauseProcesses = new List<string>();
        }
    }

    public class Library
    {
        public List<Category> Groups { get; set; }
        public List<Entry> Entries { get; set; }
        public Preferences Settings { get; set; }

        public Library()
        {
            Groups = new List<Category>();
            Entries = new List<Entry>();
            Settings = new Preferences();
        }

        public static Library Starter()
        {
            Library lib = new Library();
            Category tools = new Category { Name = "常用工具", Prefix = "WD", Color = "#8BA5C7" };
            Category files = new Category { Name = "文件管理", Prefix = "DS", Color = "#6EB89B" };
            Category media = new Category { Name = "媒体控制", Prefix = "SA", Color = "#9E95C7" };
            lib.Groups.AddRange(new [] { tools, files, media });
            string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
            lib.Entries.Add(new Entry { Group=tools.Id, Name="记事本", Kind="app", Target=Path.Combine(sys,"notepad.exe"), Code="WDSSS" });
            lib.Entries.Add(new Entry { Group=tools.Id, Name="计算器", Kind="app", Target=Path.Combine(sys,"calc.exe"), Code="WDWA" });
            lib.Entries.Add(new Entry { Group=tools.Id, Name="屏幕截图", Kind="keys", Target="91+16+83", Code="WDAW" });
            lib.Entries.Add(new Entry { Group=files.Id, Name="文件资源管理器", Kind="keys", Target="91+69", Code="DSAD" });
            string documents=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if(String.IsNullOrWhiteSpace(documents)) documents=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Documents");
            lib.Entries.Add(new Entry { Group=files.Id, Name="我的文档", Kind="folder", Target=documents, Code="DSWS" });
            lib.Entries.Add(new Entry { Group=media.Id, Name="播放 / 暂停", Kind="system", Target="play", Code="SADW" });
            lib.Entries.Add(new Entry { Group=media.Id, Name="静音切换", Kind="system", Target="mute", Code="SASA" });
            return lib;
        }

        public Library Copy() { return Store.Decode(Store.Encode(this)); }

        // Older libraries may have empty or overlapping prefixes. Keep them editable
        // without ever guessing which group the user meant to open.
        public bool HasUsablePrefix(Category group)
        {
            return Rules.CheckPrefix(Groups, group.Id, group.Prefix)==null;
        }

        public Category SelectedGroup(string sequence)
        {
            if (String.IsNullOrEmpty(sequence)) return null;
            return Groups.FirstOrDefault(g => sequence.StartsWith(g.Prefix,StringComparison.Ordinal) && HasUsablePrefix(g));
        }

        public string ChangePrefix(string groupId, string newPrefix)
        {
            Category group = Groups.First(g => g.Id == groupId);
            string invalid=Rules.CheckPrefix(Groups,groupId,newPrefix);
            if (invalid!=null) return invalid;
            if (group.Prefix == newPrefix) return null;
            Dictionary<Entry,string> proposed = new Dictionary<Entry,string>();
            foreach (Entry item in Entries.Where(e => e.Group == groupId))
            {
                string suffix = item.Code.Substring(group.Prefix.Length);
                string code = group.Prefix == "" && suffix.StartsWith(newPrefix, StringComparison.Ordinal)
                    ? suffix : newPrefix + suffix;
                proposed.Add(item, code);
            }
            foreach (var pair in proposed)
            {
                string problem = Rules.CheckCode(Entries, pair.Key.Id, pair.Value, newPrefix, proposed);
                if (problem != null) return "「" + pair.Key.Name + "」" + problem;
            }
            foreach (var pair in proposed) pair.Key.Code = pair.Value;
            group.Prefix = newPrefix;
            return null;
        }

        public bool MoveGroup(string groupId, int delta)
        {
            if (delta == 0) return false;
            int idx = Groups.FindIndex(g => g.Id == groupId);
            if (idx < 0) return false;
            int next = idx + (delta < 0 ? -1 : 1);
            if (next < 0 || next >= Groups.Count) return false;
            Category tmp = Groups[idx];
            Groups[idx] = Groups[next];
            Groups[next] = tmp;
            return true;
        }

        public bool MoveEntry(string entryId, int delta)
        {
            if (delta == 0) return false;
            int idx = Entries.FindIndex(e => e.Id == entryId);
            if (idx < 0) return false;
            string groupId = Entries[idx].Group;
            int step = delta < 0 ? -1 : 1;
            int targetIdx = -1;
            for (int i = idx + step; i >= 0 && i < Entries.Count; i += step)
            {
                if (Entries[i].Group == groupId) { targetIdx = i; break; }
            }
            if (targetIdx < 0) return false;
            Entry tmp = Entries[idx];
            Entries[idx] = Entries[targetIdx];
            Entries[targetIdx] = tmp;
            return true;
        }

        public bool ReorderGroup(string draggedId, string targetId, bool insertAfter)
        {
            if (String.IsNullOrEmpty(draggedId) || String.IsNullOrEmpty(targetId) || draggedId == targetId) return false;
            int draggedIdx = Groups.FindIndex(g => g.Id == draggedId);
            int targetIdx = Groups.FindIndex(g => g.Id == targetId);
            if (draggedIdx < 0 || targetIdx < 0) return false;
            Category dragged = Groups[draggedIdx];
            Groups.RemoveAt(draggedIdx);
            int newTargetIdx = Groups.FindIndex(g => g.Id == targetId);
            int insertIdx = insertAfter ? newTargetIdx + 1 : newTargetIdx;
            if (insertIdx == draggedIdx)
            {
                Groups.Insert(draggedIdx, dragged);
                return false;
            }
            Groups.Insert(insertIdx, dragged);
            return true;
        }

        public bool ReorderEntry(string draggedId, string targetId, bool insertAfter)
        {
            if (String.IsNullOrEmpty(draggedId) || String.IsNullOrEmpty(targetId) || draggedId == targetId) return false;
            int draggedIdx = Entries.FindIndex(e => e.Id == draggedId);
            int targetIdx = Entries.FindIndex(e => e.Id == targetId);
            if (draggedIdx < 0 || targetIdx < 0) return false;
            Entry dragged = Entries[draggedIdx];
            Entry target = Entries[targetIdx];
            if (dragged.Group != target.Group) return false;
            string groupId = dragged.Group;
            var beforeOrder = Entries.Where(e => e.Group == groupId).Select(e => e.Id).ToList();
            Entries.RemoveAt(draggedIdx);
            int newTargetIdx = Entries.FindIndex(e => e.Id == targetId);
            int insertIdx = insertAfter ? newTargetIdx + 1 : newTargetIdx;
            Entries.Insert(insertIdx, dragged);
            var afterOrder = Entries.Where(e => e.Group == groupId).Select(e => e.Id).ToList();
            if (beforeOrder.SequenceEqual(afterOrder, StringComparer.Ordinal))
            {
                Entries.RemoveAt(insertIdx);
                Entries.Insert(draggedIdx, dragged);
                return false;
            }
            return true;
        }

        public List<Entry> FindCombosReferencing(string entryId)
        {
            if (String.IsNullOrEmpty(entryId)) return new List<Entry>();
            return Entries.Where(e => e != null && e.Kind == "combo" && e.Id != entryId &&
                Rules.ParseComboSteps(e.Target).Contains(entryId, StringComparer.Ordinal)).ToList();
        }

        public int RemoveEntryCleaningCombos(string entryId)
        {
            if (String.IsNullOrEmpty(entryId)) return 0;
            if (Entries.RemoveAll(e => e.Id == entryId) == 0) return 0;
            var toRemove = new Queue<string>();
            toRemove.Enqueue(entryId);
            var touched = new HashSet<string>(StringComparer.Ordinal);
            while (toRemove.Count > 0)
            {
                string deadId = toRemove.Dequeue();
                for (int i = Entries.Count - 1; i >= 0; i--)
                {
                    Entry e = Entries[i];
                    if (e.Kind != "combo") continue;
                    var steps = Rules.ParseComboSteps(e.Target);
                    int before = steps.Count;
                    steps.RemoveAll(id => String.Equals(id, deadId, StringComparison.Ordinal));
                    if (steps.Count == before) continue;
                    touched.Add(e.Id);
                    if (steps.Count == 0)
                    {
                        Entries.RemoveAt(i);
                        toRemove.Enqueue(e.Id);
                    }
                    else
                    {
                        e.Target = Rules.FormatComboSteps(steps);
                    }
                }
            }
            return touched.Count;
        }
    }

    public static class Rules
    {
        public static readonly string[] Kinds = { "app", "file", "folder", "web", "keys", "system", "script", "combo" };
        public static readonly string[] KindNames = { "应用程序", "文件", "文件夹", "网页", "键盘快捷键", "系统控制", "命令 / 脚本", "组合战备" };
        public static readonly string[] Commands = { "mute", "volup", "voldown", "play", "next", "prev", "desktop", "settings", "lock" };
        public static readonly string[] CommandNames = { "静音切换", "增大音量", "减小音量", "播放 / 暂停", "下一曲", "上一曲", "显示桌面", "打开 Windows 设置", "锁定电脑" };
        public static readonly string[] OverlayPositions = { "top-left", "top-center", "top-right", "bottom-left", "bottom-right" };
        public static readonly string[] OverlayPositionNames = { "左上角", "顶部居中", "右上角", "左下角", "右下角" };
        public static readonly string[] DirectionKeyModes = { "wasd", "arrows", "both" };
        public static readonly string[] DirectionKeyModeNames = { "仅 WASD", "仅方向键", "WASD 与方向键" };
        public static readonly string[] OverlayMonitors = { "foreground", "cursor", "primary" };
        public static readonly string[] OverlayMonitorNames = { "前台窗口所在屏", "鼠标所在屏", "主显示器" };
        public static readonly string[] GlassPresets = { "smoke", "clear", "frost" };
        public static readonly string[] GlassPresetNames = { "深烟", "通透", "浅霜" };
        public static readonly string[] ScriptShells = { "powershell", "cmd" };
        public static readonly string[] ScriptShellNames = { "PowerShell", "命令提示符 (CMD)" };
        public static string NormalizeOverlayPosition(string pos)
        {
            if (!String.IsNullOrEmpty(pos) && OverlayPositions.Contains(pos)) return pos;
            return "top-left";
        }
        public static string NormalizeDirectionKeys(string mode)
        {
            if (!String.IsNullOrEmpty(mode) && DirectionKeyModes.Contains(mode)) return mode;
            return "wasd";
        }
        public static string NormalizeOverlayMonitor(string monitor)
        {
            if (!String.IsNullOrEmpty(monitor) && OverlayMonitors.Contains(monitor)) return monitor;
            return "foreground";
        }
        public static string NormalizeGlassPreset(string preset)
        {
            if (!String.IsNullOrEmpty(preset) && GlassPresets.Contains(preset)) return preset;
            return "smoke";
        }
        public static string NormalizeScriptShell(string shell)
        {
            if (!String.IsNullOrEmpty(shell) && ScriptShells.Contains(shell)) return shell;
            return "powershell";
        }
        public static string NormalizeProcessName(string name)
        {
            if (String.IsNullOrWhiteSpace(name)) return "";
            string cleaned = name.Trim().Trim('"').Trim();
            if (cleaned.Length == 0) return "";
            if (cleaned.IndexOf('\\') >= 0 || cleaned.IndexOf('/') >= 0)
            {
                try { cleaned = Path.GetFileName(cleaned); }
                catch (ArgumentException) { return ""; }
            }
            if (String.IsNullOrWhiteSpace(cleaned)) return "";
            if (!cleaned.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                cleaned += ".exe";
            return cleaned.ToLowerInvariant();
        }
        public static List<string> ParseComboSteps(string target)
        {
            var result = new List<string>();
            if (String.IsNullOrWhiteSpace(target)) return result;
            foreach (string part in target.Split(','))
            {
                string id = part.Trim();
                if (id.Length > 0) result.Add(id);
            }
            return result;
        }
        public static string FormatComboSteps(IEnumerable<string> ids)
        {
            if (ids == null) return "";
            return String.Join(",", ids.Where(s => !String.IsNullOrWhiteSpace(s)).Select(s => s.Trim()));
        }
        public static string ValidateCombo(IEnumerable<Entry> entries, string entryId, string target)
        {
            var steps = ParseComboSteps(target);
            if (steps.Count == 0) return "请至少添加一个组合步骤。";
            var byId = new Dictionary<string, Entry>(StringComparer.Ordinal);
            if (entries != null)
            {
                foreach (Entry e in entries)
                {
                    if (e != null && !String.IsNullOrWhiteSpace(e.Id) && !byId.ContainsKey(e.Id))
                        byId.Add(e.Id, e);
                }
            }
            foreach (string stepId in steps)
            {
                if (!String.IsNullOrEmpty(entryId) && String.Equals(stepId, entryId, StringComparison.Ordinal))
                    return "组合战备不能引用自身。";
                if (!byId.ContainsKey(stepId))
                    return "引用的战备不存在，可能已被删除。";
            }
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            if (!String.IsNullOrEmpty(entryId)) visiting.Add(entryId);
            foreach (string stepId in steps)
            {
                if (HasComboCycle(stepId, entryId, steps, byId, visiting, visited))
                    return "组合战备不能存在循环引用。";
            }
            return null;
        }
        private static bool HasComboCycle(string nodeId, string selfId, List<string> selfSteps,
            Dictionary<string, Entry> byId, HashSet<string> visiting, HashSet<string> visited)
        {
            if (visiting.Contains(nodeId)) return true;
            if (visited.Contains(nodeId)) return false;
            List<string> nextSteps;
            if (!String.IsNullOrEmpty(selfId) && String.Equals(nodeId, selfId, StringComparison.Ordinal))
            {
                nextSteps = selfSteps;
            }
            else
            {
                Entry node;
                if (!byId.TryGetValue(nodeId, out node) || node.Kind != "combo")
                {
                    visited.Add(nodeId);
                    return false;
                }
                nextSteps = ParseComboSteps(node.Target);
            }
            visiting.Add(nodeId);
            foreach (string next in nextSteps)
            {
                if (HasComboCycle(next, selfId, selfSteps, byId, visiting, visited))
                    return true;
            }
            visiting.Remove(nodeId);
            visited.Add(nodeId);
            return false;
        }
        public static bool IsSequence(string s, int min, int max)
        {
            return s != null && s.Length >= min && s.Length <= max && s.All(c => "WASD".Contains(c));
        }
        public static string CheckPrefix(IEnumerable<Category> groups,string excludeId,string prefix)
        {
            if (!IsSequence(prefix,1,7)) return "请为此分类录入 1～7 个方向。";
            foreach (Category other in groups)
            {
                if (other.Id==excludeId || String.IsNullOrEmpty(other.Prefix)) continue;
                if (other.Prefix==prefix) return "「"+other.Name+"」已使用这个分类前缀。";
                if (prefix.StartsWith(other.Prefix,StringComparison.Ordinal) || other.Prefix.StartsWith(prefix,StringComparison.Ordinal))
                    return "与「"+other.Name+"」冲突，分类前缀不能是另一个前缀的开头。";
            }
            return null;
        }
        private static string CheckCodeShape(string code, string prefix)
        {
            if (!IsSequence(code, 2, 8)) return "完整指令须为 2～8 个方向，包含分类前缀。";
            if (!code.StartsWith(prefix, StringComparison.Ordinal)) return "指令必须以分类前缀开头。";
            if (prefix.Length == code.Length) return "请在分类前缀后再输入方向。";
            return null;
        }
        private static string Conflict(Entry other, bool duplicate)
        {
            return "与「" + other.Name + (duplicate ? "」的指令重复。" : "」存在前缀冲突，完整指令不能是另一条的开头。");
        }
        public static string CheckCode(IEnumerable<Entry> entries, string excludeId, string code, string prefix,
                                       Dictionary<Entry,string> changes = null)
        {
            string problem = CheckCodeShape(code, prefix);
            if (problem != null) return problem;
            foreach (Entry other in entries)
            {
                if (other.Id == excludeId) continue;
                string existing;
                if (changes == null || !changes.TryGetValue(other, out existing)) existing = other.Code;
                if (existing.StartsWith(code, StringComparison.Ordinal) || code.StartsWith(existing, StringComparison.Ordinal))
                    return Conflict(other, existing == code);
            }
            return null;
        }
        internal static List<string> SuggestSuffixes(Library lib, Category group, string excludeId, string currentCode)
        {
            const string directions = "WASD";
            const int maxCodeLength = 8;
            const int limit = 12;
            var suggestions = new List<string>();
            if (lib == null || group == null || !lib.HasUsablePrefix(group)) return suggestions;

            string prefix = group.Prefix;
            var occupied = new HashSet<string>(StringComparer.Ordinal);
            var ancestors = new HashSet<string>(StringComparer.Ordinal);
            foreach (Entry other in lib.Entries)
            {
                if (other.Id == excludeId) continue;
                string existing = other.Code;
                if (prefix.StartsWith(existing, StringComparison.Ordinal)) return suggestions;
                if (!existing.StartsWith(prefix, StringComparison.Ordinal)) continue;
                occupied.Add(existing);
                for (int length = prefix.Length + 1; length < existing.Length && length <= maxCodeLength; length++)
                    ancestors.Add(existing.Substring(0, length));
            }

            var pending = new Queue<string>();
            pending.Enqueue(prefix);
            var singleDirections = new List<string>();
            while (pending.Count > 0)
            {
                string parent = pending.Dequeue();
                foreach (char direction in directions)
                {
                    string code = parent + direction;
                    // An occupied code also blocks every longer code in its branch.
                    if (occupied.Contains(code)) continue;
                    if (code.Length < maxCodeLength) pending.Enqueue(code);
                    if (code == currentCode || ancestors.Contains(code)) continue;

                    string suffix = code.Substring(prefix.Length);
                    // Keep single directions in reserve because they occupy an entire branch.
                    if (suffix.Length == 1) singleDirections.Add(suffix);
                    else suggestions.Add(suffix);
                    if (suggestions.Count == limit) return suggestions;
                }
            }
            suggestions.AddRange(singleDirections.Take(limit - suggestions.Count));
            return suggestions;
        }
        internal static string DirectionQuery(string query)
        {
            if (String.IsNullOrEmpty(query)) return "";
            var directions = new StringBuilder(query.Length);
            foreach (char c in query)
            {
                if (Char.IsWhiteSpace(c)) continue;
                switch (c)
                {
                    case 'W': case 'w': case '↑': directions.Append('W'); break;
                    case 'A': case 'a': case '←': directions.Append('A'); break;
                    case 'S': case 's': case '↓': directions.Append('S'); break;
                    case 'D': case 'd': case '→': directions.Append('D'); break;
                    default: return "";
                }
            }
            return directions.ToString();
        }
        public static void Validate(Library lib)
        {
            if (lib == null || lib.Groups == null || lib.Groups.Count == 0 || lib.Entries == null || lib.Settings == null)
                throw new InvalidDataException("配置不完整。");
            if (!new[] {"hold","tap","double"}.Contains(lib.Settings.Mode) ||
                !new[] {"fade","slide","none"}.Contains(lib.Settings.Animation) ||
                (!String.IsNullOrEmpty(lib.Settings.OverlayPosition) && !OverlayPositions.Contains(lib.Settings.OverlayPosition)) ||
                (!String.IsNullOrEmpty(lib.Settings.DirectionKeys) && !DirectionKeyModes.Contains(lib.Settings.DirectionKeys)) ||
                (!String.IsNullOrEmpty(lib.Settings.OverlayMonitor) && !OverlayMonitors.Contains(lib.Settings.OverlayMonitor)) ||
                (!String.IsNullOrEmpty(lib.Settings.GlassPreset) && !GlassPresets.Contains(lib.Settings.GlassPreset)) ||
                (lib.Settings.PauseProcesses != null && lib.Settings.PauseProcesses.Any(String.IsNullOrWhiteSpace)) ||
                !Keys.ValidTrigger(lib.Settings.Trigger, lib.Settings.DirectionKeys) || lib.Settings.Modifiers < 0 || lib.Settings.Modifiers > 15)
                throw new InvalidDataException("呼叫设置无效。");
            var ids = new HashSet<string>();
            var groups = new Dictionary<string,Category>(StringComparer.Ordinal);
            foreach (Category g in lib.Groups)
            {
                if (g == null || String.IsNullOrWhiteSpace(g.Id) || !ids.Add(g.Id) || String.IsNullOrWhiteSpace(g.Name) ||
                    !IsSequence(g.Prefix, 0, 7) || String.IsNullOrEmpty(g.Color) ||
                    !System.Text.RegularExpressions.Regex.IsMatch(g.Color, @"^#[a-fA-F0-9]{6}\z"))
                    throw new InvalidDataException("分类信息无效。");
                groups.Add(g.Id, g);
            }
            foreach (Entry e in lib.Entries)
            {
                Category g;
                if (e == null || e.Group == null || !groups.TryGetValue(e.Group, out g) ||
                    String.IsNullOrWhiteSpace(e.Id) || !ids.Add(e.Id) || String.IsNullOrWhiteSpace(e.Name)
                    || !Kinds.Contains(e.Kind) || String.IsNullOrWhiteSpace(e.Target) ||
                    (e.Kind == "system" && !Commands.Contains(e.Target)) || (e.Kind == "keys" && !Keys.ValidKeys(e.Target)) ||
                    (e.Kind == "script" && (String.IsNullOrWhiteSpace(e.ScriptShell) || !ScriptShells.Contains(e.ScriptShell))) ||
                    (e.Kind != "script" && !String.IsNullOrEmpty(e.ScriptShell) && !ScriptShells.Contains(e.ScriptShell)))
                    throw new InvalidDataException("战备信息无效。");
                string problem = CheckCodeShape(e.Code, g.Prefix);
                if (problem != null) throw new InvalidDataException(e.Name + " " + problem);
            }
            foreach (Entry e in lib.Entries)
            {
                if (e.Kind != "combo") continue;
                string comboError = ValidateCombo(lib.Entries, e.Id, e.Target);
                if (comboError != null) throw new InvalidDataException(e.Name + " " + comboError);
            }
            // In ordinal order a duplicate or extension immediately follows its prefix.
            // Sort a view only: the stored list also controls the user's display order.
            Entry previous = null;
            foreach (Entry e in lib.Entries.OrderBy(item => item.Code, StringComparer.Ordinal))
            {
                if (previous != null && e.Code.StartsWith(previous.Code, StringComparison.Ordinal))
                    throw new InvalidDataException(e.Name + " " + Conflict(previous, previous.Code == e.Code));
                previous = e;
            }
        }
    }

    public static class Store
    {
        public static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HD2Call", "config.json");
        public static string Encode(Library value) { return new JavaScriptSerializer().Serialize(value); }
        private static void Normalize(Library lib)
        {
            if (lib == null) return;
            if (lib.Settings != null)
            {
                if (String.IsNullOrEmpty(lib.Settings.OverlayPosition)) lib.Settings.OverlayPosition = "top-left";
                if (String.IsNullOrEmpty(lib.Settings.DirectionKeys)) lib.Settings.DirectionKeys = "wasd";
                if (String.IsNullOrEmpty(lib.Settings.OverlayMonitor)) lib.Settings.OverlayMonitor = "foreground";
                if (String.IsNullOrEmpty(lib.Settings.GlassPreset)) lib.Settings.GlassPreset = "smoke";
                if (lib.Settings.PauseProcesses == null) lib.Settings.PauseProcesses = new List<string>();
                else
                {
                    var cleaned = new List<string>();
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (string proc in lib.Settings.PauseProcesses)
                    {
                        string norm = Rules.NormalizeProcessName(proc);
                        if (norm.Length > 0 && seen.Add(norm)) cleaned.Add(norm);
                    }
                    lib.Settings.PauseProcesses = cleaned;
                }
            }
            if (lib.Entries != null)
            {
                foreach (Entry e in lib.Entries)
                {
                    if (e == null) continue;
                    if (e.Arguments == null) e.Arguments = "";
                    if (e.WorkingDir == null) e.WorkingDir = "";
                    if (String.IsNullOrEmpty(e.ScriptShell)) e.ScriptShell = "powershell";
                }
            }
        }
        public static Library Decode(string json)
        {
            Library result = new JavaScriptSerializer().Deserialize<Library>(json);
            Normalize(result);
            return result;
        }
        public static Library Load(string path)
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            Library result;
            try { result = Decode(json); }
            catch (Exception ex)
            {
                if (!(ex is ArgumentException || ex is InvalidOperationException || ex is FormatException ||
                      ex is InvalidCastException || ex is OverflowException)) throw;
                throw new InvalidDataException("配置文件格式无效。", ex);
            }
            if (result != null && result.Groups != null)
            {
                foreach (Category group in result.Groups)
                    if (group != null && group.Color != null &&
                        System.Text.RegularExpressions.Regex.IsMatch(group.Color, @"^#[a-fA-F0-9]{6}\n\z"))
                        group.Color = group.Color.Substring(0, group.Color.Length - 1);
            }
            Rules.Validate(result);
            return result;
        }
        public static void Export(Library lib, string path)
        {
            Rules.Validate(lib);
            if (String.IsNullOrWhiteSpace(path)) throw new ArgumentException("导出路径无效。", "path");
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            string temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, Encode(lib), new UTF8Encoding(false));
                if (File.Exists(full)) File.Replace(temp, full, null);
                else File.Move(temp, full);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static Library Import(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
                throw new FileNotFoundException("找不到要导入的配置文件。", path);
            return Load(path);
        }
        internal static Library LoadOrCreate(string path, out string recovery)
        {
            recovery = null;
            bool corrupt = false;
            try { return Load(path); }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (InvalidDataException) { corrupt = true; }

            // Validate the exact bytes we will install. Never rotate a bad primary into .bak.
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                try { File.Copy(path + ".bak", temp); }
                catch (FileNotFoundException)
                {
                    if (corrupt) throw new InvalidDataException("当前配置损坏，且未找到备份。");
                    Library initial = Library.Starter();
                    Rules.Validate(initial);
                    File.WriteAllText(temp, Encode(initial), new UTF8Encoding(false));
                    File.Move(temp, path);
                    return initial;
                }
                Library restored = Load(temp);
                if (corrupt)
                {
                    File.Replace(temp, path, path + ".invalid-" + Guid.NewGuid().ToString("N"));
                    recovery = "当前配置无法读取。已保留原文件，并恢复上次可用的配置。";
                }
                else
                {
                    File.Move(temp, path);
                    recovery = "未找到当前配置，已从备份恢复上次可用的配置。";
                }
                return restored;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static void Save(string path, Library value)
        {
            Rules.Validate(value);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, Encode(value), new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    public static class Keys
    {
        public const int Esc = 27;
        public static int Modifier(int key)
        {
            if (key == 17 || key == 162 || key == 163) return 1;
            if (key == 16 || key == 160 || key == 161) return 2;
            if (key == 18 || key == 164 || key == 165) return 4;
            if (key == 91 || key == 92) return 8;
            return 0;
        }
        public static bool MatchesTrigger(int trigger, int key)
        {
            if (trigger == key) return true;
            if (trigger == 17) return key == 162 || key == 163;
            if (trigger == 16) return key == 160 || key == 161;
            if (trigger == 18) return key == 164 || key == 165;
            return false;
        }
        public static bool ValidTrigger(int key)
        {
            return ValidTrigger(key, "wasd");
        }
        public static bool ValidTrigger(int key, string directionMode)
        {
            return key >= 8 && key < 255 && key != Esc && Direction(key, directionMode) == '\0' && key != 91 && key != 92;
        }
        public static char Direction(int key)
        {
            switch (key) { case 87: return 'W'; case 65: return 'A'; case 83: return 'S'; case 68: return 'D'; default: return '\0'; }
        }
        public static char Direction(int key, string directionMode)
        {
            string mode = Rules.NormalizeDirectionKeys(directionMode);
            if (mode == "wasd" || mode == "both")
            {
                char wasd = Direction(key);
                if (wasd != '\0') return wasd;
            }
            if (mode == "arrows" || mode == "both")
            {
                switch (key) { case 38: return 'W'; case 37: return 'A'; case 40: return 'S'; case 39: return 'D'; }
            }
            return '\0';
        }
        public static bool ValidKeys(string value)
        {
            if (String.IsNullOrEmpty(value)) return false;
            var parts = value.Split('+');
            if (parts.Length > 5) return false;
            int mask = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                int key;
                if (!int.TryParse(parts[i], out key) || key < 8 || key >= 255) return false;
                int mod = Modifier(key);
                if (i == parts.Length - 1) return mod == 0;
                if (mod == 0 || (mask & mod) != 0) return false;
                mask |= mod;
            }
            return false;
        }
        public static string Chord(int modifiers, int key)
        {
            return ((modifiers & 8) != 0 ? "91+" : "") + ((modifiers & 1) != 0 ? "17+" : "") +
                   ((modifiers & 4) != 0 ? "18+" : "") + ((modifiers & 2) != 0 ? "16+" : "") + key;
        }
        public static string Arrows(string code)
        {
            return code.Replace('W','↑').Replace('A','←').Replace('S','↓').Replace('D','→');
        }
    }

    // Built once per published library, outside the keyboard hook. A null value
    // means a valid partial sequence; a missing key means a wrong direction.
    internal sealed class CallIndex
    {
        internal readonly Library Library;
        internal readonly Dictionary<string,Category> Groups = new Dictionary<string,Category>(StringComparer.Ordinal);
        internal readonly Dictionary<string,Entry> Entries = new Dictionary<string,Entry>(StringComparer.Ordinal);

        internal CallIndex(Library library)
        {
            Library = library;
            var usable = new Dictionary<string,string>(StringComparer.Ordinal);
            foreach (Category group in library.Groups)
            {
                if (!library.HasUsablePrefix(group)) continue;
                usable.Add(group.Id, group.Prefix);
                Add(Groups, group.Prefix, 0, group);
            }
            foreach (Entry entry in library.Entries)
            {
                string prefix;
                if (usable.TryGetValue(entry.Group, out prefix) && entry.Code.StartsWith(prefix, StringComparison.Ordinal))
                    Add(Entries, entry.Code, prefix.Length, entry);
            }
        }
        private static void Add<T>(Dictionary<string,T> table, string code, int start, T value) where T : class
        {
            for (int i = start + 1; i < code.Length; i++) table[code.Substring(0,i)] = null;
            table[code] = value;
        }
    }

    internal sealed class KeyReleaseTracker
    {
        private const long GraceMs = 250;
        private const int RequiredMisses = 2;

        private sealed class Press
        {
            internal readonly long DownMs;
            internal int Misses;
            internal Press(long ms) { DownMs = ms; }
        }

        private readonly Dictionary<int, Press> presses = new Dictionary<int, Press>();
        private readonly List<int> released = new List<int>();

        internal IEnumerable<int> DownKeys { get { return presses.Keys; } }
        internal bool Contains(int key) { return presses.ContainsKey(key); }
        internal bool Remove(int key) { return presses.Remove(key); }
        internal void Clear() { presses.Clear(); }
        internal void PressKey(int key, long ms)
        {
            if (!presses.ContainsKey(key)) presses.Add(key, new Press(ms));
        }

        internal void Reconcile(long ms, Func<int, bool> isKeyDown, Func<int, bool> isConsumed)
        {
            released.Clear();
            foreach (var pair in presses)
            {
                if (isConsumed(pair.Key) || ms - pair.Value.DownMs < GraceMs) continue;
                if (isKeyDown(pair.Key)) pair.Value.Misses = 0;
                else if (++pair.Value.Misses >= RequiredMisses) released.Add(pair.Key);
            }
            foreach (int key in released) presses.Remove(key);
        }
    }

    // This state machine accepts only virtual key events. No text is decoded or logged.
    // Input changes are produced synchronously so that UI work stays out of the keyboard hook.
    public class CallEngine
    {
        public const int DoubleTapWindowMs = 500;
        internal const long ConsumedStaleTimeoutMs = 30000;
        internal const long RepeatSuppressGapMs = 1000;
        internal CallIndex Index { get; private set; }
        private Entry pending;
        private readonly Dictionary<int, long> consumed = new Dictionary<int, long>();
        private readonly Dictionary<int, long> consumedLastDown = new Dictionary<int, long>();
        private readonly Dictionary<int, long> suppressedRepeats = new Dictionary<int, long>();
        private readonly KeyReleaseTracker passthrough = new KeyReleaseTracker();
        private readonly List<int> staleKeys = new List<int>();
        private long lastActivityMs;
        private long firstTap = -1;
        private int firstTapKey;
        private bool firstTapDown;
        private int activeTriggerKey;
        public Category Selected { get; private set; }
        public bool Active { get; private set; }
        public string Code { get; private set; }
        public bool Changed { get; private set; }
        public bool Wrong { get; private set; }
        public Entry Result { get; private set; }
        public long LastTapGapMs { get; private set; }
        public bool Waiting { get { return firstTap >= 0; } }
        public CallEngine(Library lib) { Reset(lib); }
        public void Reset(Library lib)
        {
            ApplyIndex(new CallIndex(lib));
        }
        internal void ApplyIndex(CallIndex next)
        {
            Index = next;
            LastTapGapMs = 0;
            // Swallowed keys keep their ownership until release or timeout.
            Cancel();
        }
        public void ClearConsumed()
        {
            consumed.Clear();
            consumedLastDown.Clear();
            suppressedRepeats.Clear();
            passthrough.Clear();
            firstTapDown = false;
            firstTapKey = 0;
            activeTriggerKey = 0;
        }
        public void Cancel()
        {
            Active = false; Code = ""; Wrong = false; Changed = true; Result = null;
            firstTap = -1; firstTapDown = false; firstTapKey = 0; activeTriggerKey = 0;
            Selected = null;
            pending = null;
        }
        public bool ClearExpired(long ms)
        {
            if (firstTap >= 0 && !firstTapDown && ms - firstTap > DoubleTapWindowMs)
            {
                firstTap = -1;
                firstTapKey = 0;
                return true;
            }
            return false;
        }
        internal bool IsConsumed(int key) { return consumed.ContainsKey(key); }
        internal bool IsRepeatSuppressed(int key) { return suppressedRepeats.ContainsKey(key); }

        internal void Reconcile(long ms, Func<int, bool> isPassthroughKeyDown, ICollection<int> clearedConsumedKeys = null)
        {
            Changed = false;
            Result = null;
            passthrough.Reconcile(ms, isPassthroughKeyDown, IsConsumed);
            if (firstTapDown && !IsConsumed(firstTapKey) && !passthrough.Contains(firstTapKey))
            {
                firstTapDown = false;
                firstTapKey = 0;
            }
            PruneSuppressedRepeats(ms);
            ClearStaleConsumed(ms, clearedConsumedKeys);
            ClearExpired(ms);
        }

        private void PruneSuppressedRepeats(long ms)
        {
            if (suppressedRepeats.Count == 0) return;
            staleKeys.Clear();
            foreach (var pair in suppressedRepeats)
                if (ms - pair.Value > RepeatSuppressGapMs) staleKeys.Add(pair.Key);
            foreach (int key in staleKeys) suppressedRepeats.Remove(key);
        }

        private void ConsumeKey(int key, long ms)
        {
            consumed.Add(key, ms);
            consumedLastDown.Add(key, ms);
        }

        private void ClearStaleConsumed(long ms, ICollection<int> clearedConsumedKeys)
        {
            // Windows never records a swallowed down event in its asynchronous key state.
            bool activeTimedOut = Active && ms - lastActivityMs >= ConsumedStaleTimeoutMs;
            if (activeTimedOut) Cancel();
            if (Active || consumed.Count == 0) return;

            staleKeys.Clear();
            foreach (var pair in consumed)
                if (activeTimedOut || ms - pair.Value >= ConsumedStaleTimeoutMs) staleKeys.Add(pair.Key);
            foreach (int key in staleKeys)
            {
                long lastDown;
                if (consumedLastDown.TryGetValue(key, out lastDown) && ms - lastDown <= RepeatSuppressGapMs)
                    suppressedRepeats[key] = lastDown;
                consumed.Remove(key);
                consumedLastDown.Remove(key);
                if (clearedConsumedKeys != null) clearedConsumedKeys.Add(key);
                if (firstTapDown && key == firstTapKey) Cancel();
            }
        }
        private void Finish(Entry entry)
        {
            Cancel();
            Result = entry;
        }
        private void AddDirection(char direction)
        {
            Changed=true;
            string next=Code+direction;
            if(Selected==null)
            {
                Category group;
                Wrong=!Index.Groups.TryGetValue(next,out group);
                Code=Wrong?"":next;
                Selected=group;
                return;
            }
            Wrong=!Index.Entries.TryGetValue(next,out pending);
            // Keep the open category when a suffix is mistyped.
            Code=Wrong?Selected.Prefix:next;
            if(pending!=null && Index.Library.Settings.Mode!="hold") Finish(pending);
        }
        private void PrepareKeyEvent(long ms, ICollection<int> clearedConsumedKeys)
        {
            Changed = false;
            Result = null;
            PruneSuppressedRepeats(ms);
            ClearStaleConsumed(ms, clearedConsumedKeys);
            ClearExpired(ms);
        }

        public bool Handle(int key, bool down, long ms, int mods, bool blocked)
        {
            PrepareKeyEvent(ms, null);
            return HandleKey(key, down, ms, mods, blocked);
        }

        internal bool Handle(int key, bool down, long ms, IEnumerable<int> downModifiers, bool blocked,
            ICollection<int> clearedConsumedKeys)
        {
            PrepareKeyEvent(ms, clearedConsumedKeys);
            int mods = 0;
            if (down && Keys.MatchesTrigger(Index.Library.Settings.Trigger, key))
            {
                // The hook removes reported keys from its tracker after this event.
                foreach (int modifier in downModifiers)
                    if (!clearedConsumedKeys.Contains(modifier)) mods |= Keys.Modifier(modifier);
            }
            return HandleKey(key, down, ms, mods, blocked);
        }

        private bool HandleKey(int key, bool down, long ms, int mods, bool blocked)
        {
            Preferences settings = Index.Library.Settings;
            if (blocked && (Active || Waiting))
            {
                bool changed = Changed || Active;
                Cancel();
                Changed = changed;
            }
            if (!down)
            {
                if (firstTapDown && key == firstTapKey)
                {
                    firstTapDown = false;
                    firstTapKey = 0;
                }
                if (suppressedRepeats.Remove(key)) return true;
                if (passthrough.Remove(key)) return false;
                if (!consumed.Remove(key)) return false;
                consumedLastDown.Remove(key);
                if (Active && settings.Mode == "hold" && key == activeTriggerKey)
                    Finish(pending);
                return true;
            }
            if (IsRepeatSuppressed(key))
            {
                suppressedRepeats[key] = ms;
                return true;
            }
            if (passthrough.Contains(key)) return false;
            if (IsConsumed(key))
            {
                consumedLastDown[key] = ms;
                return true;
            }
            bool trigger = Keys.MatchesTrigger(settings.Trigger, key);
            if (blocked)
            {
                // Repeats and key-up must follow the original key-down across resume.
                passthrough.PressKey(key, ms);
                return false;
            }
            if (trigger && !Active)
            {
                // Require physical release of the first tap before any second tap can activate.
                if (firstTapDown)
                {
                    passthrough.PressKey(key, ms);
                    return false;
                }
                // Windows may pair AltGr with a synthetic left Ctrl.
                int others = mods & ~Keys.Modifier(key);
                if (key == 165 && others == 1 && settings.Modifiers == 0) others = 0;
                if (others != settings.Modifiers)
                {
                    firstTap = -1; firstTapDown = false; firstTapKey = 0;
                    passthrough.PressKey(key, ms);
                    return false;
                }
                if (settings.Mode == "double")
                {
                    if (firstTap < 0 || ms - firstTap > DoubleTapWindowMs)
                    {
                        firstTap = ms;
                        firstTapKey = key;
                        firstTapDown = true;
                        LastTapGapMs = 0;
                        // A single Ctrl/Shift press still belongs to normal keyboard shortcuts.
                        if (Keys.Modifier(key) == 1 || Keys.Modifier(key) == 2)
                        {
                            passthrough.PressKey(key, ms);
                            return false;
                        }
                        ConsumeKey(key, ms);
                        return true;
                    }
                    LastTapGapMs = ms - firstTap;
                }
                ConsumeKey(key, ms);
                firstTap = -1; firstTapDown = false; firstTapKey = 0;
                activeTriggerKey = key;
                lastActivityMs = ms;
                Active = true; Code = ""; Selected = null; Changed = true; Wrong = false;
                return true;
            }
            firstTap = -1; firstTapDown = false; firstTapKey = 0;
            if (!Active)
            {
                passthrough.PressKey(key, ms);
                return false;
            }
            // Consume both edges of the cancel key, including automatic repeats.
            ConsumeKey(key, ms);
            char dir = Keys.Direction(key, settings.DirectionKeys);
            if (dir == '\0') Cancel();
            else
            {
                lastActivityMs = ms;
                AddDirection(dir);
            }
            return true;
        }
    }
}
