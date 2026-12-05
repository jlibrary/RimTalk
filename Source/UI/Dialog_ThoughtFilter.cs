using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimTalk.UI;

/// <summary>
/// Lets players exclude individual thoughts from AI triggers, context, and pawn memory.
/// </summary>
public class Dialog_ThoughtFilter : Window
{
    private Vector2 _scrollPosition = Vector2.zero;
    private string _filterText = "";
    private readonly HashSet<string> _collapsedMods = new();
    private List<IGrouping<string, ThoughtDef>> _cachedGroups;
    private string _lastFilter;

    public Dialog_ThoughtFilter()
    {
        doCloseX = true;
        closeOnAccept = true;
        closeOnCancel = true;
        draggable = true;
        absorbInputAroundWindow = true;
        preventCameraMotion = false;
    }

    public override Vector2 InitialSize => new(650f, 620f);

    public override void PostClose()
    {
        base.PostClose();
        Settings.Get()?.Write();
    }

    // Many thoughts have no def label and only name their stages (e.g. "ate without table").
    private static string GetLabel(ThoughtDef def)
    {
        if (!def.label.NullOrEmpty()) return def.LabelCap;
        var stageLabel = def.stages?.FirstOrDefault(s => s != null && !s.label.NullOrEmpty())?.label;
        return stageLabel.NullOrEmpty() ? def.defName : stageLabel.CapitalizeFirst();
    }

    private static string GetDescription(ThoughtDef def)
    {
        if (!def.description.NullOrEmpty()) return def.description;
        return def.stages?.FirstOrDefault(s => s != null && !s.description.NullOrEmpty())?.description;
    }

    private static bool Matches(ThoughtDef def, string search)
    {
        if (def.defName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (def.label != null && def.label.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (def.modContentPack?.Name != null && def.modContentPack.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        return def.stages != null && def.stages.Any(s =>
            s?.label != null && s.label.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private List<IGrouping<string, ThoughtDef>> GetThoughtGroups()
    {
        if (_cachedGroups != null && _filterText == _lastFilter)
            return _cachedGroups;

        _lastFilter = _filterText;
        IEnumerable<ThoughtDef> filtered = DefDatabase<ThoughtDef>.AllDefsListForReading;
        if (!string.IsNullOrWhiteSpace(_filterText))
        {
            string search = _filterText.Trim();
            filtered = filtered.Where(def => Matches(def, search));
        }

        _cachedGroups = filtered
            .OrderBy(GetLabel)
            .GroupBy(def => def.modContentPack?.Name ?? "Core")
            .OrderBy(g => g.Key.Equals("Core", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(g => g.Key)
            .ToList();

        return _cachedGroups;
    }

    private static void SetAll(IEnumerable<ThoughtDef> defs, bool enabled)
    {
        var settings = Settings.Get();
        foreach (var def in defs)
            settings.EnabledThoughtDefs[def.defName] = enabled;
    }

    public override void DoWindowContents(Rect inRect)
    {
        var settings = Settings.Get();

        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "RimTalk.Settings.ThoughtFilterTitle".Translate());
        Text.Font = GameFont.Small;

        Text.Font = GameFont.Tiny;
        GUI.color = new Color(0.85f, 0.85f, 0.85f);
        string desc = "RimTalk.Settings.ThoughtFilterDesc".Translate();
        float descHeight = Text.CalcHeight(desc, inRect.width);
        Widgets.Label(new Rect(0f, 34f, inRect.width, descHeight), desc);
        GUI.color = Color.white;
        Text.Font = GameFont.Small;

        float controlY = 38f + descHeight;
        Rect searchRect = new Rect(0f, controlY, inRect.width - 230f, 28f);
        _filterText = Widgets.TextField(searchRect, _filterText);

        var groups = GetThoughtGroups();

        // Select/Deselect apply to the currently visible (search-filtered) thoughts
        Rect selectAllRect = new Rect(searchRect.xMax + 10f, controlY, 100f, 28f);
        if (UIUtil.ButtonText(selectAllRect, "RimTalk.Settings.SelectAll".Translate()))
            SetAll(groups.SelectMany(g => g), true);

        Rect deselectAllRect = new Rect(selectAllRect.xMax + 10f, controlY, 100f, 28f);
        if (UIUtil.ButtonText(deselectAllRect, "RimTalk.Settings.DeselectAll".Translate()))
            SetAll(groups.SelectMany(g => g), false);

        float listY = controlY + 36f;
        float listHeight = inRect.height - listY - 45f;
        Rect outRect = new Rect(0f, listY, inRect.width, listHeight);

        float viewHeight = 20f;
        foreach (var group in groups)
        {
            viewHeight += 26f;
            if (!_collapsedMods.Contains(group.Key))
                viewHeight += group.Count() * 26f;
        }

        Rect viewRect = new Rect(0f, 0f, outRect.width - 16f, Mathf.Max(viewHeight, listHeight));
        Widgets.BeginScrollView(outRect, ref _scrollPosition, viewRect);

        float curY = 0f;
        foreach (var group in groups)
        {
            curY = DrawGroup(group, viewRect.width, curY, settings);
        }

        Widgets.EndScrollView();

        Rect closeBtnRect = new Rect((inRect.width - 120f) / 2f, inRect.height - 35f, 120f, 30f);
        if (UIUtil.ButtonText(closeBtnRect, "Close".Translate()))
            Close();
    }

    private float DrawGroup(IGrouping<string, ThoughtDef> group, float width, float curY, RimTalkSettings settings)
    {
        bool isCollapsed = _collapsedMods.Contains(group.Key);

        Rect headerRect = new Rect(0f, curY, width, 24f);
        Widgets.DrawHighlightIfMouseover(headerRect);

        Rect toggleRect = new Rect(headerRect.x + 2f, headerRect.y + 3f, 18f, 18f);
        if (Widgets.ButtonImage(toggleRect, isCollapsed ? TexButton.Reveal : TexButton.Collapse))
        {
            if (isCollapsed) _collapsedMods.Remove(group.Key);
            else _collapsedMods.Add(group.Key);
        }

        int total = 0, enabled = 0;
        foreach (var def in group)
        {
            total++;
            if (settings.IsThoughtEnabled(def.defName)) enabled++;
        }

        var state = enabled == 0 ? MultiCheckboxState.Off
            : enabled == total ? MultiCheckboxState.On
            : MultiCheckboxState.Partial;

        Rect headerCheckRect = new Rect(toggleRect.xMax + 4f, headerRect.y, headerRect.width - (toggleRect.xMax + 4f), 24f);
        var newState = UIUtil.CheckboxMultiLabeledLeft(headerCheckRect, $"{group.Key} ({total})", state, Color.cyan);
        if (newState != state)
            SetAll(group, state != MultiCheckboxState.On);

        curY += 26f;
        if (isCollapsed) return curY;

        foreach (var def in group)
        {
            Rect rowRect = new Rect(40f, curY, width - 40f, 24f);
            bool isEnabled = settings.IsThoughtEnabled(def.defName);
            if (UIUtil.CheckboxLabeledLeft(rowRect, $"{GetLabel(def)} ({def.defName})", ref isEnabled, GetDescription(def)))
                settings.EnabledThoughtDefs[def.defName] = isEnabled;
            curY += 26f;
        }

        return curY;
    }
}
