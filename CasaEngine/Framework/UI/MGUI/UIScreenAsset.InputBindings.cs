using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.UI.MGUI;

/// <summary>What an envelope says about the buttons a player exchanges (ADR-0398).</summary>
public sealed partial class UIScreenAsset
{
    /// <summary>The rows that exchange the buttons of a player. Null when the envelope declares none.</summary>
    public UIScreenInputBindingRowsData InputBindingRows { get; set; }

    private void LoadInputBindingRows(JObject element)
    {
        const string key = "input_binding_rows";
        InputBindingRows = null;

        if (element[key] is not { } value)
        {
            return;
        }

        if (value is not JObject node)
        {
            CommandFormatErrors.Add($"{key} must be an object, but is a {value.Type}.");
            return;
        }

        InputBindingRows = new UIScreenInputBindingRowsData
        {
            Setting = ReadTextOrChoice(node, "setting", $"{key}.setting", out var setting),
            SettingByParameter = setting,
        };

        if (node["action_images"] is JObject images)
        {
            foreach (var property in images.Properties())
            {
                InputBindingRows.ActionImages.Add(new UIScreenActionImageData
                {
                    Action = property.Name,
                    Image = ReadOptionalString(images, property.Name, $"{key}.action_images.{property.Name}"),
                });
            }
        }
        else if (node["action_images"] is { } other)
        {
            CommandFormatErrors.Add($"{key}.action_images must be an object, but is a {other.Type}.");
        }

        foreach (var (row, location) in ReadObjects(node, "rows", $"{key}.rows"))
        {
            InputBindingRows.Rows.Add(new UIScreenInputBindingRowData
            {
                Element = ReadOptionalString(row, "element", $"{location}.element"),
                Button = ReadOptionalString(row, "button", $"{location}.button"),
                Image = ReadOptionalString(row, "image", $"{location}.image"),
                HeldMarker = ReadOptionalString(row, "held_marker", $"{location}.held_marker"),
                LeaveAnimation = ReadOptionalString(row, "leave_animation", $"{location}.leave_animation"),
                EnterAnimation = ReadOptionalString(row, "enter_animation", $"{location}.enter_animation"),
            });
        }
    }
}
