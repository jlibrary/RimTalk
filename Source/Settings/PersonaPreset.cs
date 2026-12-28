using Verse;

namespace RimTalk;

/// <summary>A named persona stored in mod settings, shared by all saves.</summary>
public class PersonaPreset : IExposable
{
    public string Name = "";
    public string Persona = "";
    public float Chattiness = 1f;

    public void ExposeData()
    {
        Scribe_Values.Look(ref Name, "name", "");
        Scribe_Values.Look(ref Persona, "persona", "");
        Scribe_Values.Look(ref Chattiness, "chattiness", 1f);
    }
}
