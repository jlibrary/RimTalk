using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace RimTalk.UI;

/// <summary>Dropdown for saving, loading and deleting persona presets.</summary>
public static class PersonaPresetMenu
{
    private const float DeleteIconSize = 20f;

    /// <param name="onLoad">Fills the editor only; the pawn changes when the player presses Save.</param>
    public static void Open(string persona, float chattiness, string defaultName, Action<PersonaPreset> onLoad)
    {
        var options = new List<FloatMenuOption> { SaveOption((persona ?? "").Trim(), chattiness, defaultName) };
        options.AddRange(Settings.Get().PersonaPresets.OrderBy(p => p.Name).Select(p => LoadOption(p, onLoad)));
        Find.WindowStack.Add(new FloatMenu(options));
    }

    private static FloatMenuOption SaveOption(string persona, float chattiness, string defaultName)
    {
        if (persona.Length == 0)
            return new FloatMenuOption("RimTalk.PersonaPreset.SaveCurrentEmpty".Translate(), null);

        return new FloatMenuOption("RimTalk.PersonaPreset.SaveCurrent".Translate(), () =>
            Find.WindowStack.Add(new Dialog_PersonaPresetName(defaultName, name => Save(name, persona, chattiness))));
    }

    private static FloatMenuOption LoadOption(PersonaPreset preset, Action<PersonaPreset> onLoad)
    {
        string tooltip = $"{preset.Persona}\n\n{"RimTalk.PersonaEditor.Chattiness".Translate()}: {preset.Chattiness:0.00}";
        return new FloatMenuOption(preset.Name, () => onLoad(preset),
            extraPartWidth: DeleteIconSize + 10f, extraPartOnGUI: rect => DrawDeleteButton(rect, preset))
        {
            extraPartRightJustified = true,
            tooltip = new TipSignal(tooltip)
        };
    }

    /// <summary>Returning true closes the menu.</summary>
    private static bool DrawDeleteButton(Rect rect, PersonaPreset preset)
    {
        var iconRect = new Rect(rect.x + 5f, rect.y + (rect.height - DeleteIconSize) / 2f, DeleteIconSize, DeleteIconSize);
        if (!Widgets.ButtonImage(iconRect, TexButton.CloseXSmall)) return false;

        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            "RimTalk.PersonaPreset.DeleteConfirm".Translate(preset.Name),
            () =>
            {
                var settings = Settings.Get();
                settings.PersonaPresets.Remove(preset);
                settings.Write();
            },
            destructive: true));
        return true;
    }

    private static void Save(string name, string persona, float chattiness)
    {
        var existing = Settings.Get().PersonaPresets.FirstOrDefault(p => p.Name == name);
        if (existing == null)
        {
            var preset = new PersonaPreset { Name = name };
            Settings.Get().PersonaPresets.Add(preset);
            Store(preset, persona, chattiness);
            return;
        }

        Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
            "RimTalk.PersonaPreset.OverwriteConfirm".Translate(name),
            () => Store(existing, persona, chattiness)));
    }

    private static void Store(PersonaPreset preset, string persona, float chattiness)
    {
        preset.Persona = persona;
        preset.Chattiness = chattiness;
        Settings.Get().Write();
        Messages.Message("RimTalk.PersonaPreset.Saved".Translate(preset.Name), MessageTypeDefOf.TaskCompletion, false);
    }
}
