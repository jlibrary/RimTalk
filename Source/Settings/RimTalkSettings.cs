using System;
using System.Collections.Generic;
using RimTalk.Client.Player2;
using RimTalk.Data;
using RimTalk.Prompt;
using UnityEngine;
using Verse;

namespace RimTalk;

public class RimTalkSettings : ModSettings
{
    public List<ApiConfig> CloudConfigs = [];
    public int CurrentCloudConfigIndex = 0;
    public ApiConfig LocalConfig = new() { Provider = AIProvider.Local };
    public bool UseCloudProviders = true;
    public bool UseSimpleConfig = true;
    public AIProvider SimpleProvider = AIProvider.Google;
    public string SimpleApiKey = "";
    public string SimplePlayer2ApiKey = "";
    // Stable per-install id for the OpenCode gateway's x-opencode-session header.
    public string OpenCodeSessionId = "";
    public bool IsUsingFallbackModel = false;
    public bool IsEnabled = true;
    public int TalkInterval = 10;
    public int ReplyInterval = 4;
    public bool ProcessNonRimTalkInteractions = true;
    public bool AllowSimultaneousConversations = false;
    public bool HideServerErrorNotifications = false;
    public string SimpleModeInstruction = null;
    public string CustomInstruction = "";
    
    // New Prompt System
    public PromptManager PromptSystem = new();
    public bool UseAdvancedPromptMode = false;  // Default to Simple Mode
    
    public enum BubbleDisplayMode
    {
        Native = 0,
        InteractionBubbles = 1,
        Disabled = 2
    }

    public enum SpeechBubbleTheme
    {
        Dark = 0,
        Light = 1
    }

    public enum BorderThicknessMode
    {
        Thin = 0,
        Normal = 1,
        Thick = 2
    }

    public BubbleDisplayMode BubbleMode = BubbleDisplayMode.Native;
    public SpeechBubbleTheme BubbleTheme = SpeechBubbleTheme.Light;
    public BorderThicknessMode BubbleBorderThickness = BorderThicknessMode.Normal;
    public GameFont BubbleFontSize = GameFont.Tiny;
    public float BubbleCustomFontSize = 11f;
    public float BubbleDurationMultiplier = 1f;
    public float BubbleScale = 1f;
    public float BubbleOpacity = 0.90f;
    public float BubbleVerticalOffset = 1.0f;
    public float BubblePadding = 0.5f;
    public bool BubbleUseColors = true;
    public bool BubbleUrgentShake = true;
    public bool BubbleScaleWithZoom = false;

    public void ResetBubbleSettings()
    {
        BubbleTheme = SpeechBubbleTheme.Light;
        BubbleBorderThickness = BorderThicknessMode.Normal;
        BubbleFontSize = GameFont.Tiny;
        BubbleCustomFontSize = 11f;
        BubbleDurationMultiplier = 1f;
        BubbleScale = 1f;
        BubbleOpacity = 0.90f;
        BubbleVerticalOffset = 1.0f;
        BubblePadding = 0.5f;
        BubbleUseColors = true;
        BubbleUrgentShake = true;
        BubbleScaleWithZoom = false;
    }

    public bool? ShowQuickSettings = true;
    public Dictionary<string, bool> EnabledArchivableTypes = new();
    public Dictionary<string, bool> FastTrackInteractions = new();
    public Dictionary<string, bool> EnabledThoughtDefs = new();
    public string BlockedEventKeywords = "";
    public Dictionary<string, string> DetectedThinkingLevels = new();
    public bool DisplayTalkWhenDrafted = true;
    public bool AllowMonologue = true;
    public bool AllowSlavesToTalk = true;
    public bool AllowPrisonersToTalk = true;
    public bool AllowOtherFactionsToTalk = false;
    public bool AllowEnemiesToTalk = false;
    public bool AllowCustomConversation = true;
    public bool EnableDialoguePresets = false;
    public string LastLoadedLanguage = null;
    public List<CustomDialoguePreset> DialoguePresets = [];
    public List<PersonaPreset> PersonaPresets = [];
    public Settings.PlayerDialogueMode PlayerDialogueMode = Settings.PlayerDialogueMode.Manual;
    public string PlayerName = "Player";
    public string PlayerPersona = "";
    public bool ContinueDialogueWhileSleeping = false;
    public bool EnableSleepDialogue = true;
    public bool AllowBabiesToTalk = true;
    public bool AllowNonHumanToTalk = true;
    public bool AllowAnnouncement = true;
    public bool ApplyMoodAndSocialEffects = false;
    public int DisableAiAtSpeed = 0;
    public Settings.ButtonDisplayMode ButtonDisplay = Settings.ButtonDisplayMode.Toggle;

    public ContextSettings Context = new();

    // Debug mode settings
    public bool DebugModeEnabled = false;
    public string DebugSortColumn;
    public bool DebugSortAscending = true;

    // Overlay settings
    public bool OverlayEnabled = true;
    public bool OverlayShowGroupColors = true;
    public bool OverlayAlignNameColumn = false;
    public bool OverlayShowTargetName = false;
    public float OverlayOpacity = 0.5f;
    public float OverlayFontSize = 15f;
    public bool OverlayDrawAboveUI = true;
    public OverlayIndicatorType OverlayIndicatorMode = OverlayIndicatorType.Disabled;
    public Rect OverlayRectDebug = new(200f, 200f, 600f, 450f);
    public Rect OverlayRectNonDebug = new(200f, 200f, 400f, 250f);

    public enum OverlayIndicatorType
    {
        BottomLedChase,
        Disabled
    }

    /// <summary>
    /// Gets the first active and valid API configuration.
    /// Checks the active provider type (Cloud or Local) and returns the first enabled config with a valid API key/URL.
    /// </summary>
    /// <returns>The active ApiConfig, or null if no valid configuration is found.</returns>
    public ApiConfig GetActiveConfig()
    {
        if (UseSimpleConfig)
        {
            if (SimpleProvider == AIProvider.Player2)
            {
                bool hasKey = !string.IsNullOrWhiteSpace(SimplePlayer2ApiKey);
                bool isAppRunning = Player2Client.GetLocalAppStatusCached() == true;
                if (!hasKey && !isAppRunning) return null;

                return new ApiConfig
                {
                    ApiKey = SimplePlayer2ApiKey,
                    Provider = AIProvider.Player2,
                    SelectedModel = "Default",
                    IsEnabled = true
                };
            }

            if (!string.IsNullOrWhiteSpace(SimpleApiKey))
            {
                return new ApiConfig
                {
                    ApiKey = SimpleApiKey,
                    Provider = AIProvider.Google,
                    SelectedModel = IsUsingFallbackModel ? Constant.FallbackCloudModel : Constant.DefaultCloudModel,
                    IsEnabled = true
                };
            }

            return null;
        }

        if (UseCloudProviders)
        {
            if (CloudConfigs.Count == 0) return null;

            // Start searching from the current index
            for (int i = 0; i < CloudConfigs.Count; i++)
            {
                int index = (CurrentCloudConfigIndex + i) % CloudConfigs.Count;
                var config = CloudConfigs[index];
                if (config.IsValid())
                {
                    CurrentCloudConfigIndex = index; // Update the current index
                    return config;
                }
            }
            return null; // No valid config found
        }
        else
        {
            // Check local configuration
            if (LocalConfig != null && LocalConfig.IsValid())
            {
                return LocalConfig;
            }
        }

        return null;
    }

    /// <summary>
    /// Advances the current cloud configuration index to the next valid configuration.
    /// </summary>
    public void TryNextConfig()
    {
        if (CloudConfigs.Count <= 1) return; // No need to advance if 0 or 1 config

        int originalIndex = CurrentCloudConfigIndex;
        for (int i = 1; i < CloudConfigs.Count; i++) // Start from the next one
        {
            int nextIndex = (originalIndex + i) % CloudConfigs.Count;
            var config = CloudConfigs[nextIndex];
            if (config.IsValid())
            {
                CurrentCloudConfigIndex = nextIndex;
                // Called from the AI request thread; Scribe is global, so save from the main-thread tick queue
                Error.AIErrorHandler.EnqueueMessage(Write); // Save the updated index
                return;
            }
        }
        // If no other valid config is found, we stay at the current index or revert to original if it was valid
        // For now, we'll just stay at the current index.
        Error.AIErrorHandler.EnqueueMessage(Write); // Save in case the original was invalid and we couldn't find a new one.
    }

    /// <summary>
    /// Gets the currently active Gemini model, handling custom model names.
    /// </summary>
    /// <returns>The name of the model to use for Gemini API calls.</returns>
    public string GetCurrentModel()
    {
        var activeConfig = GetActiveConfig();
        if (activeConfig == null) return Constant.DefaultCloudModel;

        return activeConfig.GetEffectiveModelName();
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref SimpleModeInstruction, "simpleModeInstruction", null, true);
        Scribe_Values.Look(ref CustomInstruction, "customInstruction", "");

        Scribe_Collections.Look(ref CloudConfigs, "cloudConfigs", LookMode.Deep);
        Scribe_Deep.Look(ref LocalConfig, "localConfig");
        Scribe_Values.Look(ref UseCloudProviders, "useCloudProviders", true);
        Scribe_Values.Look(ref UseSimpleConfig, "useSimpleConfig", true);
        Scribe_Values.Look(ref SimpleProvider, "simpleProvider", AIProvider.Google);
        Scribe_Values.Look(ref SimpleApiKey, "simpleApiKey", "");
        Scribe_Values.Look(ref SimplePlayer2ApiKey, "simplePlayer2ApiKey", "");
        Scribe_Values.Look(ref OpenCodeSessionId, "openCodeSessionId", "");
        // Look resets a missing key to "", so generate here once; it is saved when settings are next written.
        if (string.IsNullOrEmpty(OpenCodeSessionId))
            OpenCodeSessionId = Guid.NewGuid().ToString("N").Substring(0, 8);
        Scribe_Values.Look(ref IsEnabled, "isEnabled", true);
        Scribe_Values.Look(ref TalkInterval, "talkInterval", 10);
        Scribe_Values.Look(ref ReplyInterval, "replyInterval", 4);
        Scribe_Values.Look(ref ProcessNonRimTalkInteractions, "processNonRimTalkInteractions", true);
        Scribe_Values.Look(ref AllowSimultaneousConversations, "allowSimultaneousConversations", false);
        Scribe_Values.Look(ref HideServerErrorNotifications, "hideServerErrorNotifications", false);
        BubbleDisplayMode? savedMode = BubbleMode;
        Scribe_Values.Look(ref savedMode, "bubbleMode", null, true);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            if (savedMode == null)
            {
                // Existing user upgrading from v1.2: seamlessly preserve Interaction Bubbles if active
                BubbleMode = ModsConfig.IsActive("Jaxe.Bubbles")
                    ? BubbleDisplayMode.InteractionBubbles
                    : BubbleDisplayMode.Native;
            }
            else
            {
                BubbleMode = savedMode.Value;
            }
        }
        Scribe_Values.Look(ref BubbleTheme, "bubbleTheme", SpeechBubbleTheme.Light, true);
        Scribe_Values.Look(ref BubbleBorderThickness, "bubbleBorderThickness", BorderThicknessMode.Normal, true);
        Scribe_Values.Look(ref BubbleFontSize, "bubbleFontSize", GameFont.Tiny, true);
        Scribe_Values.Look(ref BubbleCustomFontSize, "bubbleCustomFontSize", 11f, true);
        Scribe_Values.Look(ref BubbleDurationMultiplier, "bubbleDurationMultiplier", 1f, true);
        Scribe_Values.Look(ref BubbleScale, "bubbleScale", 1f, true);
        Scribe_Values.Look(ref BubbleOpacity, "bubbleOpacity", 0.90f, true);
        Scribe_Values.Look(ref BubbleVerticalOffset, "bubbleVerticalOffset", 1.0f, true);
        Scribe_Values.Look(ref BubblePadding, "bubblePadding", 0.5f, true);
        Scribe_Values.Look(ref BubbleUseColors, "bubbleUseColors", true, true);
        Scribe_Values.Look(ref BubbleUrgentShake, "bubbleUrgentShake", true, true);
        Scribe_Values.Look(ref BubbleScaleWithZoom, "bubbleScaleWithZoom", false);
        Scribe_Values.Look(ref DisplayTalkWhenDrafted, "displayTalkWhenDrafted", true);
        Scribe_Values.Look(ref AllowMonologue, "allowMonologue", true);
        Scribe_Values.Look(ref AllowSlavesToTalk, "allowSlavesToTalk", true);
        Scribe_Values.Look(ref AllowPrisonersToTalk, "allowPrisonersToTalk", true);
        Scribe_Values.Look(ref AllowOtherFactionsToTalk, "allowOtherFactionsToTalk", false);
        Scribe_Values.Look(ref AllowEnemiesToTalk, "allowEnemiesToTalk", false);
        Scribe_Values.Look(ref AllowCustomConversation, "allowCustomConversation", true);
        Scribe_Values.Look(ref PlayerDialogueMode, "playerDialogueMode", Settings.PlayerDialogueMode.Manual);
        Scribe_Values.Look(ref PlayerName, "playerName", "Player");
        Scribe_Values.Look(ref PlayerPersona, "playerPersona", "");
        
        Scribe_Values.Look(ref ContinueDialogueWhileSleeping, "continueDialogueWhileSleeping", false);
        Scribe_Values.Look(ref EnableSleepDialogue, "enableSleepDialogue", true);
        Scribe_Values.Look(ref DisableAiAtSpeed, "DisableAiAtSpeed", 0);
        Scribe_Collections.Look(ref EnabledArchivableTypes, "enabledArchivableTypes", LookMode.Value, LookMode.Value);
        Scribe_Collections.Look(ref FastTrackInteractions, "fastTrackInteractions", LookMode.Value, LookMode.Value);
        FastTrackInteractions ??= new Dictionary<string, bool>();
        Scribe_Collections.Look(ref EnabledThoughtDefs, "enabledThoughtDefs", LookMode.Value, LookMode.Value);
        EnabledThoughtDefs ??= new Dictionary<string, bool>();
        Scribe_Values.Look(ref BlockedEventKeywords, "blockedEventKeywords", "");
        Scribe_Collections.Look(ref DetectedThinkingLevels, "detectedThinkingLevels", LookMode.Value, LookMode.Value);
        DetectedThinkingLevels ??= new Dictionary<string, string>();
        Scribe_Values.Look(ref AllowBabiesToTalk, "allowBabiesToTalk", true);
        Scribe_Values.Look(ref AllowNonHumanToTalk, "allowNonHumanToTalk", true);
        Scribe_Values.Look(ref AllowAnnouncement, "allowAnnouncement", true);
        Scribe_Values.Look(ref ApplyMoodAndSocialEffects, "applyMoodAndSocialEffects", false);
        
        Scribe_Deep.Look(ref Context, "context");
        
        // New Prompt System
        Scribe_Deep.Look(ref PromptSystem, "promptSystem");
        Scribe_Values.Look(ref UseAdvancedPromptMode, "useAdvancedPromptMode", false);
        Scribe_Values.Look(ref ShowQuickSettings, "showQuickSettings", null);

        // Debug window settings
        Scribe_Values.Look(ref ButtonDisplay, "buttonDisplay", Settings.ButtonDisplayMode.Toggle, true);
        Scribe_Values.Look(ref DebugModeEnabled, "debugModeEnabled", false);
        Scribe_Values.Look(ref DebugSortColumn, "debugSortColumn", null);
        Scribe_Values.Look(ref DebugSortAscending, "debugSortAscending", true);
        
        // Overlay settings
        Scribe_Values.Look(ref OverlayEnabled, "overlayEnabled", true);
        Scribe_Values.Look(ref OverlayShowGroupColors, "overlayShowGroupColors", true);
        Scribe_Values.Look(ref OverlayAlignNameColumn, "overlayAlignNameColumn", false);
        Scribe_Values.Look(ref OverlayShowTargetName, "overlayShowTargetName", false);
        Scribe_Values.Look(ref OverlayOpacity, "overlayOpacity", 0.5f);
        Scribe_Values.Look(ref OverlayFontSize, "overlayFontSize", 15f);
        Scribe_Values.Look(ref OverlayDrawAboveUI, "overlayDrawAboveUI", true);
        Scribe_Values.Look(ref OverlayIndicatorMode, "overlayIndicatorMode", OverlayIndicatorType.Disabled);

        // Scribe Debug Overlay Rect
        Rect defaultDebugRect = new Rect(200f, 200f, 600f, 450f);
        float overlayDebugX = OverlayRectDebug.x;
        float overlayDebugY = OverlayRectDebug.y;
        float overlayDebugWidth = OverlayRectDebug.width;
        float overlayDebugHeight = OverlayRectDebug.height;
        Scribe_Values.Look(ref overlayDebugX, "overlayRectDebug_x", defaultDebugRect.x);
        Scribe_Values.Look(ref overlayDebugY, "overlayRectDebug_y", defaultDebugRect.y);
        Scribe_Values.Look(ref overlayDebugWidth, "overlayRectDebug_width", defaultDebugRect.width);
        Scribe_Values.Look(ref overlayDebugHeight, "overlayRectDebug_height", defaultDebugRect.height);

        // Scribe Non-Debug Overlay Rect
        Rect defaultNonDebugRect = new Rect(200f, 200f, 400f, 250f);
        float overlayNonDebugX = OverlayRectNonDebug.x;
        float overlayNonDebugY = OverlayRectNonDebug.y;
        float overlayNonDebugWidth = OverlayRectNonDebug.width;
        float overlayNonDebugHeight = OverlayRectNonDebug.height;
        Scribe_Values.Look(ref overlayNonDebugX, "overlayRectNonDebug_x", defaultNonDebugRect.x);
        Scribe_Values.Look(ref overlayNonDebugY, "overlayRectNonDebug_y", defaultNonDebugRect.y);
        Scribe_Values.Look(ref overlayNonDebugWidth, "overlayRectNonDebug_width", defaultNonDebugRect.width);
        Scribe_Values.Look(ref overlayNonDebugHeight, "overlayRectNonDebug_height", defaultNonDebugRect.height);

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            OverlayRectDebug = new Rect(overlayDebugX, overlayDebugY, overlayDebugWidth, overlayDebugHeight);
            OverlayRectNonDebug = new Rect(overlayNonDebugX, overlayNonDebugY, overlayNonDebugWidth, overlayNonDebugHeight);
        }

        bool? savedEnablePresets = EnableDialoguePresets;
        Scribe_Values.Look(ref savedEnablePresets, "enableDialoguePresets", null, true);
        Scribe_Collections.Look(ref DialoguePresets, "dialoguePresets", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            EnableDialoguePresets = savedEnablePresets ?? (DialoguePresets?.Exists(p => p.IsEnabled) == true);
        }
        Scribe_Values.Look(ref LastLoadedLanguage, "lastLoadedLanguage");
        Scribe_Collections.Look(ref PersonaPresets, "personaPresets", LookMode.Deep);
        PersonaPresets ??= [];

        // Initialize collections if null
        if (CloudConfigs == null)
            CloudConfigs = new List<ApiConfig>();
            
        if (LocalConfig == null)
            LocalConfig = new ApiConfig { Provider = AIProvider.Local };
                
        if (DialoguePresets == null || DialoguePresets.Count == 0)
            DialoguePresets = CustomDialoguePreset.CreateDefaultPresets();

        EnsureDialoguePresetsLanguage();

        if (EnabledArchivableTypes == null)
            EnabledArchivableTypes = new Dictionary<string, bool>();

        if (Context == null)
            Context = new ContextSettings();
        
        // Initialize PromptSystem if null
        if (PromptSystem == null)
            PromptSystem = new PromptManager();
        
        // Set the singleton instance
        PromptManager.SetInstance(PromptSystem);

        if (Scribe.mode == LoadSaveMode.PostLoadInit && LanguageDatabase.activeLanguage != null)
        {
            bool changed = false;
            if (PromptSystem.Presets == null || PromptSystem.Presets.Count == 0)
            {
                PromptSystem.InitializeDefaults();
                changed = true;
            }

            foreach (var preset in PromptSystem.Presets)
            {
                int beforeCount = preset.Entries.Count;
                var baseEntry = GetOrCreateBaseInstructionEntry(preset);
                if (preset.Entries.Count != beforeCount)
                    changed = true;
                if (baseEntry != null && string.IsNullOrWhiteSpace(baseEntry.Content))
                {
                    baseEntry.Content = Constant.DefaultInstruction;
                    changed = true;
                }
            }

            if (changed)
                Write();
        }
            
        // Migration Logic for Simple Mode Instruction
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            // Migrate from Legacy CustomInstruction (pre-1.2 upgrade)
            if (!string.IsNullOrWhiteSpace(CustomInstruction))
            {
                SimpleModeInstruction = CustomInstruction;
                CustomInstruction = "";
            }

            if (string.IsNullOrWhiteSpace(SimpleModeInstruction) && LanguageDatabase.activeLanguage != null)
            {
                SimpleModeInstruction = Constant.DefaultInstruction;
            }
        }

        // Ensure we have at least one cloud config
        if (CloudConfigs.Count == 0)
        {
            CloudConfigs.Add(new ApiConfig());
        }
    }

    private static PromptEntry GetOrCreateBaseInstructionEntry(PromptPreset preset)
    {
        if (preset == null) return null;

        var entry = preset.Entries.FirstOrDefault(e => e.IsBaseInstruction);
        if (entry != null) return entry;

        entry = preset.Entries.FirstOrDefault(e =>
            e.Role == PromptRole.System && e.Position == PromptPosition.Relative);
        if (entry != null) return entry;

        entry = new PromptEntry
        {
            Id = BuiltInPromptIds.BaseInstruction,
            Name = BuiltInPromptNames.BaseInstruction,
            Role = PromptRole.System,
            Position = PromptPosition.Relative,
            Content = Constant.DefaultInstruction
        };
        preset.Entries.Insert(0, entry);
        return entry;
    }

    public bool IsFastTrackInteraction(string defName)
    {
        return defName != null && FastTrackInteractions.TryGetValue(defName, out bool enabled) && enabled;
    }

    /// <summary>Thoughts are enabled unless the user explicitly unchecked them in the thought filter.</summary>
    public bool IsThoughtEnabled(string defName)
    {
        return defName == null || !EnabledThoughtDefs.TryGetValue(defName, out bool enabled) || enabled;
    }

    private static readonly char[] KeywordSeparators = [',', '\n'];

    /// <summary>Whether an event title contains any player-entered block keyword (case-insensitive).</summary>
    public bool IsEventBlockedByKeyword(string label)
    {
        if (string.IsNullOrWhiteSpace(BlockedEventKeywords) || string.IsNullOrEmpty(label)) return false;

        foreach (var raw in BlockedEventKeywords.Split(KeywordSeparators))
        {
            var keyword = raw.Trim();
            if (keyword.Length > 0 && label.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Synchronizes unmodified default dialogue presets with the active language.
    /// </summary>
    public void EnsureDialoguePresetsLanguage()
    {
        string currentLang = LanguageDatabase.activeLanguage?.folderName;
        if (string.IsNullOrEmpty(currentLang) || LastLoadedLanguage == currentLang) return;
        LastLoadedLanguage = currentLang;

        if (DialoguePresets == null) return;
        for (int i = 0; i < DialoguePresets.Count; i++)
        {
            var preset = DialoguePresets[i];
            if (preset == null || string.IsNullOrEmpty(preset.DefaultKey)) continue;

            if (!preset.IsCustomTitle)
            {
                string titleKey = $"RimTalk.PlayerSettings.{preset.DefaultKey}.Title";
                if (titleKey.CanTranslate()) preset.Title = titleKey.Translate();
            }
            if (!preset.IsCustomPrompt)
            {
                string promptKey = $"RimTalk.PlayerSettings.{preset.DefaultKey}.Prompt";
                if (promptKey.CanTranslate()) preset.Prompt = promptKey.Translate();
            }
        }
    }
}
