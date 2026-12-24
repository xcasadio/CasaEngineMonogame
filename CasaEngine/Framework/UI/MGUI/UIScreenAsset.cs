using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UI.MGUI;

public sealed partial class UIScreenAsset : ObjectBase
{
    /// <summary>The key of <see cref="ScreenClassName"/> in the file, which the errors name.</summary>
    internal const string ScreenClassNameKey = "screen_class_name";

    public string SourceXamlFile { get; set; } = string.Empty;

    public string ThemeName { get; set; } = string.Empty;

    /// <summary>
    /// Full name of the class of the game that runs the screen, derived from <see cref="DataDrivenScreen"/> (ADR-0480). Empty
    /// for a screen made of data only. Only the text is kept: a type would keep the assembly of the game loaded.
    /// </summary>
    public string ScreenClassName { get; set; } = string.Empty;

    public Point PreviewResolution { get; set; } = new(1920, 1080);

    public List<string> ResourceFiles { get; } = new();

    /// <summary>
    /// Optional design-time data file: a JSON document naming a view-model type and giving it property
    /// values, used only by the editor preview (ADR-0038). Empty when the envelope names none, and never
    /// read by the runtime.
    /// </summary>
    public string DesignTimeDataFile { get; set; } = string.Empty;

    /// <summary>
    /// True when a screen built from this envelope alone blocks the screens below it (ADR-0078). Only read by
    /// <see cref="DataDrivenScreen"/>: a screen with its own class decides this in code.
    /// </summary>
    public bool IsModal { get; set; }

    /// <summary>
    /// True when the root window of a screen built from this envelope takes the whole view, measured in design pixels,
    /// instead of keeping the size its XAML declares, so that its elements can be anchored to the view's edges (ADR-0278).
    /// Read by <see cref="DataDrivenScreen"/> and by the editor preview.
    /// </summary>
    public bool FillView { get; set; }

    /// <summary>
    /// Name of the XAML element a screen built from this envelope alone gives the keyboard focus to (ADR-0078).
    /// Empty leaves the focus to MGUI, except that the first usable button takes it from another screen holding it.
    /// </summary>
    public string DefaultFocus { get; set; } = string.Empty;

    /// <summary>The commands a screen built from this envelope alone offers its buttons (ADR-0078).</summary>
    public List<UIScreenCommandData> UICommands { get; } = new();

    /// <summary>
    /// Catalogue names or ids of the <c>.fnt</c> assets a screen built from this envelope alone holds for its lifetime
    /// (ADR-0079). Its XAML names their <c>face</c> in <c>FontFamily</c>.
    /// </summary>
    public List<string> Fonts { get; } = new();

    /// <summary>Which way the focus of a screen built from this envelope alone wraps at its ends (ADR-0080).</summary>
    public UIScreenFocusWrap FocusWrap { get; set; }

    /// <summary>
    /// The directions that move the focus of a screen built from this envelope alone while it is at the top, read
    /// through a UI input mapping (ADR-0337). <see cref="UIScreenNavigationDirections.All"/> when the file does not say.
    /// </summary>
    public UIScreenNavigationDirections NavigationDirections { get; set; }

    /// <summary>
    /// Name of the entry of <see cref="UICommands"/> a screen built from this envelope alone runs on a Cancel nothing
    /// consumed (ADR-0080). Empty runs nothing.
    /// </summary>
    public string CancelCommand { get; set; } = string.Empty;

    /// <summary>
    /// Name of the entry of <see cref="UICommands"/> a screen built from this envelope alone runs when the keyboard or
    /// the gamepad moves the focus inside its window (ADR-0080). Empty runs nothing.
    /// </summary>
    public string MoveCommand { get; set; } = string.Empty;

    /// <summary>
    /// Name of the entry of <see cref="UICommands"/> a screen built from this envelope alone starts when it loads,
    /// before its first frame (ADR-0082). Empty runs nothing.
    /// </summary>
    public string OnOpenCommand { get; set; } = string.Empty;

    /// <summary>The elements of a screen built from this envelope alone that show which element holds the focus (ADR-0082).</summary>
    public List<UIScreenFocusMarkerData> FocusMarkers { get; } = new();

    /// <summary>The named animations a screen built from this envelope alone can play (<c>ui_animations</c>).</summary>
    public List<UIScreenAnimationData> UIAnimations { get; } = new();

    /// <summary>The inputs of the project's UI mapping that run a command of a screen built from this envelope alone (<c>input_commands</c>).</summary>
    public List<UIScreenInputCommandData> InputCommands { get; } = new();

    /// <summary>
    /// True when a screen built from this envelope alone hides every one of its <see cref="FocusMarkers"/> while its
    /// command waits, for a fade or for its animations, its input being blocked then (ADR-0335). False by default: the
    /// markers follow the focus during a wait.
    /// </summary>
    public bool HideFocusMarkersWhileBlocked { get; set; }

    /// <summary>
    /// The elements the game can attach to the world, and how each is placed on its point (<c>world_attachments</c>,
    /// ADR-0435). Read by every <see cref="XamlUIScreenBase"/> built from this envelope.
    /// </summary>
    public List<UIScreenWorldAttachmentData> WorldAttachments { get; } = new();

    /// <summary>
    /// What <see cref="Load"/> could not read in <see cref="WorldAttachments"/>. Apart from <see cref="CommandFormatErrors"/>:
    /// every <see cref="XamlUIScreenBase"/> refuses an envelope with an entry here, and only a <see cref="DataDrivenScreen"/>
    /// refuses the other errors.
    /// </summary>
    public List<string> WorldAttachmentFormatErrors { get; } = new();

    /// <summary>What is wrong with a <c>preview_point</c> of <see cref="WorldAttachments"/>. Only the screen editor reads it.</summary>
    public List<string> WorldAttachmentPreviewErrors { get; } = new();

    /// <summary>
    /// What <see cref="Load"/> could not read in the fields above, <see cref="WorldAttachments"/> apart. It reports here instead of throwing because
    /// <c>AssetLoader</c> swallows what a load throws and returns a null asset, which would lose the cause.
    /// <see cref="DataDrivenScreen"/> refuses an envelope with an entry here; other screens never read those fields.
    /// </summary>
    public List<string> CommandFormatErrors { get; } = new();

    public override void Load(JObject element)
    {
        base.Load(element);

        SourceXamlFile = element["source_xaml_file"]?.GetString() ?? string.Empty;
        ThemeName = element["theme_name"]?.GetString() ?? string.Empty;
        PreviewResolution = element["preview_resolution"]?.GetPoint() ?? new Point(1920, 1080);
        DesignTimeDataFile = element["design_time_data_file"]?.GetString() ?? string.Empty;

        ResourceFiles.Clear();
        if (element["resource_files"] is JArray resourceFiles)
        {
            foreach (var resourceFile in resourceFiles)
            {
                var value = resourceFile.Value<string>();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    ResourceFiles.Add(value);
                }
            }
        }

        LoadCommandFields(element);
        UIScreenWorldAttachmentReader.Read(element, WorldAttachments, WorldAttachmentFormatErrors, WorldAttachmentPreviewErrors);
    }

    private void LoadCommandFields(JObject element)
    {
        CommandFormatErrors.Clear();
        UICommands.Clear();

        IsModal = false;
        if (element["is_modal"] is { } isModal)
        {
            if (isModal.Type == JTokenType.Boolean)
            {
                IsModal = isModal.GetBoolean();
            }
            else
            {
                CommandFormatErrors.Add($"'is_modal' must be a boolean, but is a {isModal.Type}.");
            }
        }

        FillView = false;
        if (element["fill_view"] is { } fillView)
        {
            if (fillView.Type == JTokenType.Boolean)
            {
                FillView = fillView.GetBoolean();
            }
            else
            {
                CommandFormatErrors.Add($"'fill_view' must be a boolean, but is a {fillView.Type}.");
            }
        }

        HideFocusMarkersWhileBlocked = false;
        if (element["hide_focus_markers_while_blocked"] is { } hideMarkers)
        {
            if (hideMarkers.Type == JTokenType.Boolean)
            {
                HideFocusMarkersWhileBlocked = hideMarkers.GetBoolean();
            }
            else
            {
                CommandFormatErrors.Add($"'hide_focus_markers_while_blocked' must be a boolean, but is a {hideMarkers.Type}.");
            }
        }

        ScreenClassName = ReadOptionalString(element, ScreenClassNameKey, $"'{ScreenClassNameKey}'");

        // First: the fields below may depend on a parameter.
        LoadParameters(element);
        DefaultFocus = ReadTextOrChoice(element, "default_focus", "'default_focus'", out var defaultFocus);
        DefaultFocusByParameter = defaultFocus;
        CancelCommand = ReadOptionalString(element, "cancel_command", "'cancel_command'");
        MoveCommand = ReadOptionalString(element, "move_command", "'move_command'");
        OnOpenCommand = ReadTextOrChoice(element, "on_open_command", "'on_open_command'", out var onOpenCommand);
        OnOpenCommandByParameter = onOpenCommand;
        LoadFocusWrap(element);
        LoadNavigationDirections(element);
        LoadFocusMarkers(element);
        LoadFonts(element);
        LoadAnimations(element);
        LoadInputCommands(element);
        LoadSettingsFields(element);
        LoadInputBindingRows(element);

        if (element["ui_commands"] is not { } commands)
        {
            return;
        }

        if (commands is not JArray commandArray)
        {
            CommandFormatErrors.Add($"'ui_commands' must be an array, but is a {commands.Type}.");
            return;
        }

        for (int i = 0; i < commandArray.Count; i++)
        {
            if (commandArray[i] is JObject command)
            {
                UICommands.Add(ReadCommand(command, $"ui_commands[{i}]"));
            }
            else
            {
                CommandFormatErrors.Add($"ui_commands[{i}] must be an object, but is a {commandArray[i].Type}.");
            }
        }
    }

    private void LoadFocusWrap(JObject element)
    {
        FocusWrap = UIScreenFocusWrap.None;

        string name = ReadOptionalString(element, "focus_wrap", "'focus_wrap'");
        if (name.Length == 0)
        {
            return;
        }

        if (UIScreenFocusWrapNames.TryParse(name, out var focusWrap))
        {
            FocusWrap = focusWrap;
        }
        else
        {
            CommandFormatErrors.Add(
                $"'focus_wrap' is '{name}', which is neither '{UIScreenFocusWrapNames.Vertical}' nor '{UIScreenFocusWrapNames.Horizontal}'.");
        }
    }

    private void LoadNavigationDirections(JObject element)
    {
        NavigationDirections = UIScreenNavigationDirections.All;

        string name = ReadOptionalString(element, "navigation_directions", "'navigation_directions'");
        if (name.Length == 0)
        {
            return;
        }

        if (UIScreenNavigationDirectionsNames.TryParse(name, out var directions))
        {
            NavigationDirections = directions;
        }
        else
        {
            CommandFormatErrors.Add(
                $"'navigation_directions' is '{name}', which is not '{UIScreenNavigationDirectionsNames.All}', '{UIScreenNavigationDirectionsNames.Vertical}' or '{UIScreenNavigationDirectionsNames.Horizontal}'.");
        }
    }

    private void LoadFocusMarkers(JObject element)
    {
        FocusMarkers.Clear();

        if (element["focus_markers"] is not { } markers)
        {
            return;
        }

        if (markers is not JArray markerArray)
        {
            CommandFormatErrors.Add($"'focus_markers' must be an array, but is a {markers.Type}.");
            return;
        }

        for (int i = 0; i < markerArray.Count; i++)
        {
            if (markerArray[i] is not JObject marker)
            {
                CommandFormatErrors.Add($"focus_markers[{i}] must be an object, but is a {markerArray[i].Type}.");
                continue;
            }

            FocusMarkers.Add(new UIScreenFocusMarkerData
            {
                Element = ReadOptionalString(marker, "element", $"focus_markers[{i}].element"),
                Marker = ReadOptionalString(marker, "marker", $"focus_markers[{i}].marker"),
            });
        }
    }

    private void LoadAnimations(JObject element)
    {
        UIAnimations.Clear();

        if (element["ui_animations"] is not { } animations)
        {
            return;
        }

        if (animations is not JArray animationArray)
        {
            CommandFormatErrors.Add($"'ui_animations' must be an array, but is a {animations.Type}.");
            return;
        }

        for (int i = 0; i < animationArray.Count; i++)
        {
            if (animationArray[i] is not JObject entry)
            {
                CommandFormatErrors.Add($"ui_animations[{i}] must be an object, but is a {animationArray[i].Type}.");
                continue;
            }

            var animation = new UIScreenAnimationData
            {
                Name = ReadOptionalString(entry, "name", $"ui_animations[{i}].name"),
                CompletedCommand = ReadOptionalString(entry, "completed_command", $"ui_animations[{i}].completed_command"),
            };

            if (entry["animation"] is { } document)
            {
                if (document is JObject documentObject)
                {
                    animation.Animation = (JObject)documentObject.DeepClone();
                }
                else
                {
                    CommandFormatErrors.Add($"ui_animations[{i}].animation must be an object, but is a {document.Type}.");
                }
            }

            UIAnimations.Add(animation);
        }
    }

    private void LoadInputCommands(JObject element)
    {
        InputCommands.Clear();

        if (element["input_commands"] is not { } inputCommands)
        {
            return;
        }

        if (inputCommands is not JArray inputCommandArray)
        {
            CommandFormatErrors.Add($"'input_commands' must be an array, but is a {inputCommands.Type}.");
            return;
        }

        for (int i = 0; i < inputCommandArray.Count; i++)
        {
            if (inputCommandArray[i] is not JObject entry)
            {
                CommandFormatErrors.Add($"input_commands[{i}] must be an object, but is a {inputCommandArray[i].Type}.");
                continue;
            }

            InputCommands.Add(new UIScreenInputCommandData
            {
                Input = ReadOptionalString(entry, "input", $"input_commands[{i}].input"),
                Command = ReadOptionalString(entry, "command", $"input_commands[{i}].command"),
            });
        }
    }

    private void LoadFonts(JObject element)
    {
        Fonts.Clear();

        if (element["fonts"] is not { } fonts)
        {
            return;
        }

        if (fonts is not JArray fontArray)
        {
            CommandFormatErrors.Add($"'fonts' must be an array, but is a {fonts.Type}.");
            return;
        }

        for (int i = 0; i < fontArray.Count; i++)
        {
            if (fontArray[i].Type == JTokenType.String)
            {
                Fonts.Add(fontArray[i].GetString());
            }
            else
            {
                CommandFormatErrors.Add($"fonts[{i}] must be a string, but is a {fontArray[i].Type}.");
            }
        }
    }

    private UIScreenCommandData ReadCommand(JObject element, string location)
    {
        var command = new UIScreenCommandData { Name = ReadOptionalString(element, "name", $"{location}.name") };

        if (element["actions"] is not { } actions)
        {
            return command;
        }

        if (actions is not JArray actionArray)
        {
            CommandFormatErrors.Add($"{location}.actions must be an array, but is a {actions.Type}.");
            return command;
        }

        for (int i = 0; i < actionArray.Count; i++)
        {
            if (actionArray[i] is JObject action)
            {
                command.Actions.Add(ReadAction(action, $"{location}.actions[{i}]"));
            }
            else
            {
                CommandFormatErrors.Add($"{location}.actions[{i}] must be an object, but is a {actionArray[i].Type}.");
            }
        }

        return command;
    }

    private UIScreenActionData ReadAction(JObject element, string location)
    {
        var type = UIScreenActionTypeNames.Parse(ReadOptionalString(element, "type", $"{location}.type"));

        var action = new UIScreenActionData
        {
            Type = type,
            UnknownData = type == UIScreenActionType.Unknown ? (JObject)element.DeepClone() : null,
        };

        if (type == UIScreenActionType.ResetSetting)
        {
            action.Target = ReadTextOrChoice(element, "target", $"{location}.target", out var target);
            action.TargetByParameter = target;
        }
        else
        {
            action.Target = ReadOptionalString(element, "target", $"{location}.target");
        }

        if (type != UIScreenActionType.Unknown)
        {
            ReadTexts(element, "parameters", $"{location}.parameters", action.Parameters);
        }

        if (type == UIScreenActionType.FadeScreen)
        {
            ReadFade(element, action, location);
        }
        else if (type == UIScreenActionType.Animate)
        {
            ReadAnimation(element, action, location);
        }
        else if (type is UIScreenActionType.SaveSettings or UIScreenActionType.ReloadSettings)
        {
            ReadSettingsCommands(element, action, location);
        }

        return action;
    }

    /// <summary>
    /// Reports what is malformed. Only the shape of a value is known here: whether it suits the animated path is checked
    /// by <see cref="DataDrivenScreen"/>, which also refuses a required field left out (ADR-0334).
    /// </summary>
    private void ReadAnimation(JObject element, UIScreenActionData action, string location)
    {
        action.Property = ReadOptionalString(element, "property", $"{location}.property");
        action.AnimationFrom = ReadAnimationValue(element, "from", location);
        action.AnimationTo = ReadAnimationValue(element, "to", location);
        action.DurationSeconds = ReadSeconds(element, "duration_seconds", location);
        action.DelaySeconds = ReadSeconds(element, "delay_seconds", location);
        action.Easing = ReadOptionalString(element, "easing", $"{location}.easing");
    }

    /// <summary>A number, or an array of numbers.</summary>
    private UIScreenAnimationValue ReadAnimationValue(JObject element, string key, string location)
    {
        if (element[key] is not { } value)
        {
            return null;
        }

        if (value.Type is JTokenType.Float or JTokenType.Integer)
        {
            return new UIScreenAnimationValue(value.GetSingle());
        }

        if (value is JArray { Count: > 0 } array)
        {
            var components = new float[array.Count];
            int read = 0;

            while (read < array.Count && array[read].Type is JTokenType.Float or JTokenType.Integer)
            {
                components[read] = array[read].GetSingle();
                read++;
            }

            if (read == array.Count)
            {
                return new UIScreenAnimationValue(components);
            }
        }

        CommandFormatErrors.Add($"{location}.{key} must be a number or an array of numbers, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.");
        return null;
    }

    /// <summary>
    /// Reports what is malformed. A field left out stays null and <see cref="DataDrivenScreen"/> refuses it, as it does
    /// a missing target: a fade has no default to fall back on.
    /// </summary>
    private void ReadFade(JObject element, UIScreenActionData action, string location)
    {
        action.Layer = ReadEnum<ScreenEffectLayer>(element, "layer", location);
        action.SortOrder = ReadOptionalInteger(element, "sort_order", location);
        action.BlendMode = ReadEnum<SpriteBlendMode>(element, "blend_mode", location);
        action.From = ReadColor(element, "from", location);
        action.To = ReadColor(element, "to", location);
        action.DurationSeconds = ReadSeconds(element, "duration_seconds", location);
    }

    /// <summary>An exact name of the enum: a number parses as an enum too.</summary>
    private TEnum? ReadEnum<TEnum>(JObject element, string key, string location)
        where TEnum : struct, Enum
    {
        if (element[key] is not { } value)
        {
            return null;
        }

        if (value.Type == JTokenType.String && Enum.IsDefined(typeof(TEnum), value.GetString()))
        {
            return Enum.Parse<TEnum>(value.GetString());
        }

        CommandFormatErrors.Add($"{location}.{key} must be one of {string.Join(", ", Enum.GetNames<TEnum>())}, but is '{value}'.");
        return null;
    }

    /// <summary><c>[r, g, b]</c>, opaque, or <c>[r, g, b, a]</c>, each from 0 to 255.</summary>
    private Color? ReadColor(JObject element, string key, string location)
    {
        if (element[key] is not { } value)
        {
            return null;
        }

        if (value is JArray { Count: 3 or 4 } channels)
        {
            var color = new byte[] { 0, 0, 0, byte.MaxValue };
            int read = 0;

            while (read < channels.Count && channels[read] is JValue { Value: >= 0L and <= 255L })
            {
                color[read] = channels[read].GetByte();
                read++;
            }

            if (read == channels.Count)
            {
                return new Color(color[0], color[1], color[2], color[3]);
            }
        }

        CommandFormatErrors.Add($"{location}.{key} must be [r, g, b] or [r, g, b, a], each from 0 to 255, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.");
        return null;
    }

    /// <summary>A whole number that fits an <see cref="int"/>, or null when the key is absent. Anything else is reported.</summary>
    private int? ReadOptionalInteger(JObject element, string key, string location)
    {
        if (element[key] is not { } value)
        {
            return null;
        }

        // An integer token holds a long, or a BigInteger beyond the range of a long.
        if (value is JValue { Type: JTokenType.Integer, Value: long number } && number >= int.MinValue && number <= int.MaxValue)
        {
            return (int)number;
        }

        CommandFormatErrors.Add($"{location}.{key} must be a whole number from {int.MinValue} to {int.MaxValue}, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.");
        return null;
    }

    private float? ReadSeconds(JObject element, string key, string location)
    {
        if (element[key] is not { } value)
        {
            return null;
        }

        if (value.Type is JTokenType.Float or JTokenType.Integer)
        {
            return value.GetSingle();
        }

        CommandFormatErrors.Add($"{location}.{key} must be a number, but is a {value.Type}.");
        return null;
    }

    private string ReadOptionalString(JObject element, string key, string location)
    {
        if (element[key] is not { } value)
        {
            return string.Empty;
        }

        if (value.Type == JTokenType.String)
        {
            return value.GetString();
        }

        CommandFormatErrors.Add($"{location} must be a string, but is a {value.Type}.");
        return string.Empty;
    }
}