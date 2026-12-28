using System;
using UnityEngine;
using Verse;

namespace RimTalk.UI;

public class Dialog_PersonaPresetName : Window
{
    private const string NameControl = "RimTalk_PersonaPresetName";
    private const int MaxNameLength = 40;

    private readonly Action<string> _onAccept;
    private string _name;
    private bool _focused;

    public override Vector2 InitialSize => new(320f, 170f);

    public Dialog_PersonaPresetName(string initialName, Action<string> onAccept)
    {
        _name = initialName ?? "";
        _onAccept = onAccept;
        doCloseX = true;
        closeOnAccept = false;
        absorbInputAroundWindow = true;
    }

    public override void DoWindowContents(Rect inRect)
    {
        // Consume Enter before the text field does
        Event ev = Event.current;
        bool accept = ev.type == EventType.KeyDown && ev.keyCode is (KeyCode.Return or KeyCode.KeypadEnter);
        if (accept) ev.Use();

        Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 24f, 26f), "RimTalk.PersonaPreset.Name".Translate());
        GUI.SetNextControlName(NameControl);
        _name = Widgets.TextField(new Rect(inRect.x, inRect.y + 32f, inRect.width, 32f), _name, MaxNameLength);
        if (!_focused)
        {
            Verse.UI.FocusControl(NameControl, this);
            _focused = true;
        }

        accept |= Widgets.ButtonText(new Rect(inRect.x, inRect.yMax - 35f, inRect.width, 35f), "RimTalk.PersonaEditor.Save".Translate());
        string trimmed = _name.Trim();
        if (!accept || trimmed.Length == 0) return;

        Close();
        _onAccept(trimmed);
    }
}
