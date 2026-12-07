using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ServerPickerX.Services.Themes
{
    public sealed partial class AppThemeOption : ObservableObject
    {
        public string Id { get; init; } = string.Empty;
        public string DisplayName { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public bool IsLight { get; init; }

        public string CanvasHex { get; init; } = "#000000";
        public string ShellHex { get; init; } = "#080808";
        public string CardHex { get; init; } = "#101010";
        public string ElevatedHex { get; init; } = "#181818";
        public string HoverHex { get; init; } = "#1C1C1C";
        public string SelectedHex { get; init; } = "#202020";

        public string BorderHex { get; init; } = "#262626";
        public string HoverBorderHex { get; init; } = "#555555";
        public string SelectedBorderHex { get; init; } = "#E5E5E5";
        public string SubtleBorderHex { get; init; } = "#1B1B1B";
        public string ActiveNavBorderHex { get; init; } = "#404040";
        public string BadgeBgHex { get; init; } = "#151515";
        public string OverlayBackdropHex { get; init; } = "#CC000000";

        public string TextPrimaryHex { get; init; } = "#F5F5F5";
        public string TextSecondaryHex { get; init; } = "#A3A3A3";
        public string TextMutedHex { get; init; } = "#808080";
        public string PinInactiveHex { get; init; } = "#4A4A4A";

        public string AccentHex { get; init; } = "#E5E5E5";
        public string FocusHex { get; init; } = "#FFFFFF";
        public string PrimaryBtnBgHex { get; init; } = "#F5F5F5";
        public string PrimaryBtnHoverHex { get; init; } = "#FFFFFF";
        public string PrimaryBtnFgHex { get; init; } = "#000000";
        public string SpotlightHex { get; init; } = "#FFFFFF";

        public string SemanticGreenHex { get; init; } = "#4ADE80";
        public string SemanticGreenTintHex { get; init; } = "#184ADE80";
        public string SemanticGreenBorderHex { get; init; } = "#444ADE80";
        public string SemanticGreenHoverTintHex { get; init; } = "#2A4ADE80";
        public string SemanticGreenHoverFgHex { get; init; } = "#86EFAC";

        public string SemanticAmberHex { get; init; } = "#FBBF24";
        public string SemanticAmberTintHex { get; init; } = "#18FBBF24";
        public string SemanticAmberBorderHex { get; init; } = "#44FBBF24";

        public string SemanticRedHex { get; init; } = "#F04455";
        public string SemanticRedTintHex { get; init; } = "#18F04455";
        public string SemanticRedBorderHex { get; init; } = "#44F04455";
        public string SemanticRedHoverTintHex { get; init; } = "#2AF04455";
        public string SemanticRedHoverFgHex { get; init; } = "#FF6B7A";

        public IBrush PreviewCanvasBrush => new SolidColorBrush(Color.Parse(CanvasHex));
        public IBrush PreviewCardBrush => new SolidColorBrush(Color.Parse(CardHex));
        public IBrush PreviewAccentBrush => new SolidColorBrush(Color.Parse(AccentHex));
        public IBrush PreviewBorderBrush => new SolidColorBrush(Color.Parse(BorderHex));

        [ObservableProperty]
        private bool isSelectedTheme;
    }

    public static class ThemeCatalog
    {
        public const string DefaultThemeId = "OledBlack";

        public static IReadOnlyList<AppThemeOption> AllThemes { get; } =
        [
            new AppThemeOption
            {
                Id = "OledBlack",
                DisplayName = "True OLED Black",
                Description = "Pure #000000 OLED canvas with crisp monochromatic silver highlights.",
                IsLight = false,
                CanvasHex = "#000000",
                ShellHex = "#080808",
                CardHex = "#101010",
                ElevatedHex = "#181818",
                HoverHex = "#1C1C1C",
                SelectedHex = "#202020",
                BorderHex = "#262626",
                HoverBorderHex = "#555555",
                SelectedBorderHex = "#E5E5E5",
                SubtleBorderHex = "#1B1B1B",
                ActiveNavBorderHex = "#404040",
                BadgeBgHex = "#151515",
                OverlayBackdropHex = "#CC000000",
                TextPrimaryHex = "#F5F5F5",
                TextSecondaryHex = "#A3A3A3",
                TextMutedHex = "#808080",
                PinInactiveHex = "#4A4A4A",
                AccentHex = "#E5E5E5",
                FocusHex = "#FFFFFF",
                PrimaryBtnBgHex = "#F5F5F5",
                PrimaryBtnHoverHex = "#FFFFFF",
                PrimaryBtnFgHex = "#000000",
                SpotlightHex = "#FFFFFF"
            },
            new AppThemeOption
            {
                Id = "GraphiteDark",
                DisplayName = "Normal Dark",
                Description = "Balanced slate-charcoal surfaces for everyday desktop displays.",
                IsLight = false,
                CanvasHex = "#111317",
                ShellHex = "#171A20",
                CardHex = "#1E222A",
                ElevatedHex = "#262B35",
                HoverHex = "#2C323E",
                SelectedHex = "#323947",
                BorderHex = "#343B49",
                HoverBorderHex = "#63708A",
                SelectedBorderHex = "#E2E8F0",
                SubtleBorderHex = "#262B35",
                ActiveNavBorderHex = "#4E586D",
                BadgeBgHex = "#222730",
                OverlayBackdropHex = "#B80B0D11",
                TextPrimaryHex = "#F1F5F9",
                TextSecondaryHex = "#AAB5C6",
                TextMutedHex = "#7E8A9E",
                PinInactiveHex = "#5C677A",
                AccentHex = "#E2E8F0",
                FocusHex = "#F8FAFC",
                PrimaryBtnBgHex = "#F1F5F9",
                PrimaryBtnHoverHex = "#FFFFFF",
                PrimaryBtnFgHex = "#0F172A",
                SpotlightHex = "#E2E8F0"
            },
            new AppThemeOption
            {
                Id = "CrispLight",
                DisplayName = "Light Mode",
                Description = "Clean high-contrast daylight surfaces with crisp dark typography.",
                IsLight = true,
                CanvasHex = "#F3F4F6",
                ShellHex = "#FFFFFF",
                CardHex = "#FFFFFF",
                ElevatedHex = "#ECEFF4",
                HoverHex = "#E2E6ED",
                SelectedHex = "#DCE3EE",
                BorderHex = "#D2D7E0",
                HoverBorderHex = "#8E98A8",
                SelectedBorderHex = "#18181B",
                SubtleBorderHex = "#E4E7EC",
                ActiveNavBorderHex = "#9AA4B2",
                BadgeBgHex = "#EAECEF",
                OverlayBackdropHex = "#7A111827",
                TextPrimaryHex = "#111827",
                TextSecondaryHex = "#4B5563",
                TextMutedHex = "#6B7280",
                PinInactiveHex = "#9CA3AF",
                AccentHex = "#18181B",
                FocusHex = "#111827",
                PrimaryBtnBgHex = "#18181B",
                PrimaryBtnHoverHex = "#27272A",
                PrimaryBtnFgHex = "#FFFFFF",
                SpotlightHex = "#334155",
                SemanticGreenHex = "#15803D",
                SemanticGreenTintHex = "#1616A34A",
                SemanticGreenBorderHex = "#4A16A34A",
                SemanticGreenHoverTintHex = "#2816A34A",
                SemanticGreenHoverFgHex = "#14532D",
                SemanticAmberHex = "#B45309",
                SemanticAmberTintHex = "#18D97706",
                SemanticAmberBorderHex = "#4AD97706",
                SemanticRedHex = "#DC2626",
                SemanticRedTintHex = "#16DC2626",
                SemanticRedBorderHex = "#4ADC2626",
                SemanticRedHoverTintHex = "#26DC2626",
                SemanticRedHoverFgHex = "#991B1B"
            },
            new AppThemeOption
            {
                Id = "RoyalPurple",
                DisplayName = "Amethyst Purple",
                Description = "Obsidian plum surfaces paired with vibrant violet accents and glow.",
                IsLight = false,
                CanvasHex = "#08060F",
                ShellHex = "#0E0A19",
                CardHex = "#151024",
                ElevatedHex = "#1D1731",
                HoverHex = "#241D3D",
                SelectedHex = "#2B2349",
                BorderHex = "#322952",
                HoverBorderHex = "#7C5CFA",
                SelectedBorderHex = "#C4B5FD",
                SubtleBorderHex = "#221B3A",
                ActiveNavBorderHex = "#6D54B8",
                BadgeBgHex = "#1B1530",
                OverlayBackdropHex = "#CC06040C",
                TextPrimaryHex = "#F6F3FF",
                TextSecondaryHex = "#B8AED6",
                TextMutedHex = "#8679AA",
                PinInactiveHex = "#5A4F7D",
                AccentHex = "#A78BFA",
                FocusHex = "#DDD6FE",
                PrimaryBtnBgHex = "#A78BFA",
                PrimaryBtnHoverHex = "#C4B5FD",
                PrimaryBtnFgHex = "#0C0717",
                SpotlightHex = "#A78BFA"
            },
            new AppThemeOption
            {
                Id = "CobaltBlue",
                DisplayName = "Cobalt Blue",
                Description = "Deep midnight-navy surfaces with electric sky-blue highlights.",
                IsLight = false,
                CanvasHex = "#060910",
                ShellHex = "#0A101C",
                CardHex = "#101829",
                ElevatedHex = "#172238",
                HoverHex = "#1D2B46",
                SelectedHex = "#233454",
                BorderHex = "#273A5C",
                HoverBorderHex = "#38BDF8",
                SelectedBorderHex = "#7DD3FC",
                SubtleBorderHex = "#1A2740",
                ActiveNavBorderHex = "#2E6A99",
                BadgeBgHex = "#141F33",
                OverlayBackdropHex = "#CC04070D",
                TextPrimaryHex = "#F0F7FF",
                TextSecondaryHex = "#9FB4CE",
                TextMutedHex = "#6F86A4",
                PinInactiveHex = "#4B6180",
                AccentHex = "#38BDF8",
                FocusHex = "#BAE6FD",
                PrimaryBtnBgHex = "#38BDF8",
                PrimaryBtnHoverHex = "#7DD3FC",
                PrimaryBtnFgHex = "#05121E",
                SpotlightHex = "#38BDF8"
            },
            new AppThemeOption
            {
                Id = "EmeraldForest",
                DisplayName = "Emerald Night",
                Description = "Deep forest-obsidian surfaces with crisp mint-emerald lighting.",
                IsLight = false,
                CanvasHex = "#050B08",
                ShellHex = "#09120D",
                CardHex = "#0E1C14",
                ElevatedHex = "#14271C",
                HoverHex = "#1A3224",
                SelectedHex = "#203D2C",
                BorderHex = "#244432",
                HoverBorderHex = "#34D399",
                SelectedBorderHex = "#6EE7B7",
                SubtleBorderHex = "#172D20",
                ActiveNavBorderHex = "#297352",
                BadgeBgHex = "#122319",
                OverlayBackdropHex = "#CC040906",
                TextPrimaryHex = "#ECFDF5",
                TextSecondaryHex = "#9CC5B1",
                TextMutedHex = "#6E9682",
                PinInactiveHex = "#476B59",
                AccentHex = "#34D399",
                FocusHex = "#A7F3D0",
                PrimaryBtnBgHex = "#34D399",
                PrimaryBtnHoverHex = "#6EE7B7",
                PrimaryBtnFgHex = "#04140B",
                SpotlightHex = "#34D399"
            },
            new AppThemeOption
            {
                Id = "CrimsonEmber",
                DisplayName = "Crimson Ember",
                Description = "Dark obsidian charcoal paired with sharp rose-crimson accents.",
                IsLight = false,
                CanvasHex = "#0B0608",
                ShellHex = "#130A0D",
                CardHex = "#1B0F13",
                ElevatedHex = "#251419",
                HoverHex = "#2F1920",
                SelectedHex = "#381E27",
                BorderHex = "#41232D",
                HoverBorderHex = "#FB7185",
                SelectedBorderHex = "#FDA4AF",
                SubtleBorderHex = "#2A161D",
                ActiveNavBorderHex = "#8C3346",
                BadgeBgHex = "#211217",
                OverlayBackdropHex = "#CC080405",
                TextPrimaryHex = "#FFF1F2",
                TextSecondaryHex = "#CFAAB0",
                TextMutedHex = "#96737A",
                PinInactiveHex = "#6B4E54",
                AccentHex = "#F43F5E",
                FocusHex = "#FECDD3",
                PrimaryBtnBgHex = "#F43F5E",
                PrimaryBtnHoverHex = "#FB7185",
                PrimaryBtnFgHex = "#FFFFFF",
                SpotlightHex = "#F43F5E"
            }
        ];

        public static AppThemeOption GetById(string? themeId)
        {
            if (!string.IsNullOrWhiteSpace(themeId))
            {
                AppThemeOption? match = AllThemes.FirstOrDefault(t =>
                    t.Id.Equals(themeId.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    t.DisplayName.Equals(themeId.Trim(), StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            return AllThemes[0];
        }

        public static AppThemeOption ApplyTheme(string? themeId)
        {
            AppThemeOption theme = GetById(themeId);
            Application? app = Application.Current;
            if (app == null)
            {
                return theme;
            }

            app.RequestedThemeVariant = theme.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;

            IResourceDictionary res = app.Resources;
            SetColorAndBrush(res, "OledCanvasColor", "OledCanvasBrush", theme.CanvasHex);
            SetColorAndBrush(res, "OledShellColor", "OledShellBrush", theme.ShellHex);
            SetColorAndBrush(res, "OledCardColor", "OledCardBrush", theme.CardHex);
            SetColorAndBrush(res, "OledElevatedColor", "OledElevatedBrush", theme.ElevatedHex);
            SetColorAndBrush(res, "OledHoverColor", "OledHoverBrush", theme.HoverHex);
            SetColorAndBrush(res, "OledSelectedColor", "OledSelectedBrush", theme.SelectedHex);

            SetColorAndBrush(res, "OledBorderColor", "OledBorderBrush", theme.BorderHex);
            SetColorAndBrush(res, "OledHoverBorderColor", "OledHoverBorderBrush", theme.HoverBorderHex);
            SetColorAndBrush(res, "OledSelectedBorderColor", "OledSelectedBorderBrush", theme.SelectedBorderHex);
            SetColorAndBrush(res, "OledSubtleBorderColor", "OledSubtleBorderBrush", theme.SubtleBorderHex);
            res["OledActiveNavBorderBrush"] = new SolidColorBrush(Color.Parse(theme.ActiveNavBorderHex));
            res["OledBadgeBgBrush"] = new SolidColorBrush(Color.Parse(theme.BadgeBgHex));
            res["OledOverlayBackdropBrush"] = new SolidColorBrush(Color.Parse(theme.OverlayBackdropHex));

            SetColorAndBrush(res, "OledTextPrimaryColor", "OledTextPrimaryBrush", theme.TextPrimaryHex);
            SetColorAndBrush(res, "OledTextSecondaryColor", "OledTextSecondaryBrush", theme.TextSecondaryHex);
            SetColorAndBrush(res, "OledTextMutedColor", "OledTextMutedBrush", theme.TextMutedHex);
            res["OledPinInactiveBrush"] = new SolidColorBrush(Color.Parse(theme.PinInactiveHex));

            SetColorAndBrush(res, "OledAccentColor", "OledAccentBrush", theme.AccentHex);
            SetColorAndBrush(res, "OledFocusColor", "OledFocusBrush", theme.FocusHex);
            res["ThemeSpotlightColor"] = Color.Parse(theme.SpotlightHex);
            res["SystemAccentColor"] = Color.Parse(theme.AccentHex);

            res["OledPrimaryBtnBgBrush"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnBgHex));
            res["OledPrimaryBtnHoverBrush"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnHoverHex));
            res["OledPrimaryBtnBorderBrush"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnHoverHex));
            res["OledPrimaryBtnFgBrush"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnFgHex));

            SetColorAndBrush(res, "SemanticGreenColor", "SemanticGreenBrush", theme.SemanticGreenHex);
            res["SemanticGreenTintBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticGreenTintHex));
            res["SemanticGreenBorderBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticGreenBorderHex));
            res["SemanticGreenHoverTintBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticGreenHoverTintHex));
            res["SemanticGreenHoverFgBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticGreenHoverFgHex));

            SetColorAndBrush(res, "SemanticAmberColor", "SemanticAmberBrush", theme.SemanticAmberHex);
            res["SemanticAmberTintBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticAmberTintHex));
            res["SemanticAmberBorderBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticAmberBorderHex));

            SetColorAndBrush(res, "SemanticRedColor", "SemanticRedBrush", theme.SemanticRedHex);
            res["SemanticRedTintBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticRedTintHex));
            res["SemanticRedBorderBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticRedBorderHex));
            res["SemanticRedHoverTintBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticRedHoverTintHex));
            res["SemanticRedHoverFgBrush"] = new SolidColorBrush(Color.Parse(theme.SemanticRedHoverFgHex));

            // Keep Fluent ToggleSwitch, Slider & CheckBox aligned cleanly with the selected theme
            res["CheckBoxCheckBackgroundFillChecked"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnBgHex));
            res["CheckBoxCheckBackgroundFillCheckedPointerOver"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnHoverHex));
            res["CheckBoxCheckBackgroundFillCheckedPressed"] = new SolidColorBrush(Color.Parse(theme.AccentHex));
            res["CheckBoxCheckGlyphForegroundChecked"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnFgHex));
            res["CheckBoxCheckGlyphForegroundCheckedPointerOver"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnFgHex));
            res["CheckBoxCheckGlyphForegroundCheckedPressed"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnFgHex));

            res["ToggleSwitchFillOn"] = new SolidColorBrush(Color.Parse(theme.AccentHex));
            res["ToggleSwitchFillOnPointerOver"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnHoverHex));
            res["ToggleSwitchFillOnPressed"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnBgHex));
            res["ToggleSwitchKnobFillOn"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnFgHex));
            res["ToggleSwitchKnobFillOnPointerOver"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnFgHex));

            res["SliderTrackValueFill"] = new SolidColorBrush(Color.Parse(theme.AccentHex));
            res["SliderTrackValueFillPointerOver"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnHoverHex));
            res["SliderTrackValueFillPressed"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnBgHex));
            res["SliderThumbBackground"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnBgHex));
            res["SliderThumbBackgroundPointerOver"] = new SolidColorBrush(Color.Parse(theme.PrimaryBtnHoverHex));
            res["SliderThumbBackgroundPressed"] = new SolidColorBrush(Color.Parse(theme.AccentHex));

            return theme;
        }

        private static void SetColorAndBrush(IResourceDictionary res, string colorKey, string brushKey, string hex)
        {
            Color color = Color.Parse(hex);
            res[colorKey] = color;
            res[brushKey] = new SolidColorBrush(color);
        }
    }
}
