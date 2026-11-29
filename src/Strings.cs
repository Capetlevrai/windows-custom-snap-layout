using System.Globalization;

namespace CustomFancyZone;

/// <summary>
/// Textes affichés à l'utilisateur, en français si Windows est en français, en anglais sinon.
/// Le journal (CustomFancyZone.log) reste en français : c'est un outil de diagnostic.
/// </summary>
internal static class Strings
{
    public static bool French { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr";

    private static string T(string en, string fr) => French ? fr : en;

    // Zone de notification.
    public static string MenuEditLayouts => T("Edit layouts…", "Modifier les dispositions…");
    public static string MenuOpenFolder => T("Open folder", "Ouvrir le dossier");
    public static string MenuReload => T("Reload", "Recharger");
    public static string MenuStartWithWindows => T("Start with Windows", "Lancer avec Windows");
    public static string MenuPause => T("Pause", "Pause");
    public static string MenuQuit => T("Quit", "Quitter");
    public static string MenuNative => T("Windows snap menu…", "Menu natif de Windows…");
    public static string MenuNativeOn => T("Windows snap menu: on (turn it off…)", "Menu natif de Windows : actif (le désactiver…)");
    public static string MenuNativeOff => T("Windows snap menu: off (turn it back on…)", "Menu natif de Windows : désactivé (le réactiver…)");

    public static string ConfigProblemTitle => T("CustomFancyZone: problem in layouts.json", "CustomFancyZone : problème dans layouts.json");
    public static string NativeStillOnTitle => T("CustomFancyZone: the Windows menu is still on", "CustomFancyZone : le menu de Windows est encore actif");
    public static string NativeStillOnText => T(
        "Both menus will show up on top of each other. Click here to turn off the Windows one.",
        "Les deux menus vont se superposer. Clique ici pour désactiver celui de Windows.");
    public static string AskDisableNative => T(
        "Turn off the Windows snap menu (hovering the Maximize button)?\n\n" +
        "Otherwise both menus show up on top of each other. To apply it, Windows Explorer restarts: " +
        "the taskbar disappears for a second and File Explorer windows close.",
        "Désactiver le menu d'ancrage de Windows (survol du bouton Agrandir) ?\n\n" +
        "Sinon les deux menus se superposent. Pour appliquer le réglage, l'Explorateur Windows redémarre : " +
        "la barre des tâches disparaît une seconde et les fenêtres de l'Explorateur de fichiers se ferment.");
    public static string AskEnableNative => T(
        "Turn the Windows snap menu back on?\n\n" +
        "It will show up in addition to the CustomFancyZone one. Windows Explorer restarts to apply it.",
        "Réactiver le menu d'ancrage de Windows ?\n\n" +
        "Il s'affichera en plus de celui de CustomFancyZone. L'Explorateur Windows redémarre pour l'appliquer.");

    // Menu des dispositions.
    public static string ZoomTile => "Zoom";
    public static string[] ZoomHints => French
        ? ["Dézoomer la fenêtre (Ctrl −)", "Remettre la fenêtre à 100 % (Ctrl 0)", "Zoomer la fenêtre (Ctrl +)"]
        : ["Zoom the window out (Ctrl −)", "Reset the window to 100 % (Ctrl 0)", "Zoom the window in (Ctrl +)"];
    public static string FlyoutHint => T("Click a zone to put the window there", "Clique une zone pour y placer la fenêtre");

    // Vérification de layouts.json.
    public static string DefaultLayoutName(int number) => T($"Layout {number}", $"Disposition {number}");
    public static string CannotRead(string message) => T($"Can't read the file: {message}", $"Lecture impossible : {message}");
    public static string DefaultsUsed => T("Default layouts are used.", "Dispositions par défaut utilisées.");
    public static string InvalidJson(string message) => T($"Invalid JSON: {message}", $"JSON invalide : {message}");
    public static string EmptyFile => T("Empty file.", "Fichier vide.");
    public static string NoValidLayout => T("No valid layout.", "Aucune disposition valide.");
    public static string GridRowsLength(string name) => T(
        $"\"{name}\": all \"grid\" rows must have the same length.",
        $"« {name} » : toutes les lignes de \"grid\" doivent avoir la même longueur.");
    public static string ZoneNotRectangle(string name, char zone) => T(
        $"\"{name}\": zone '{zone}' isn't a rectangle, its bounding box is used.",
        $"« {name} » : la zone '{zone}' n'est pas un rectangle, son contour englobant est utilisé.");
    public static string ZoneFormat(string name) => T(
        $"\"{name}\": each zone must be [x, y, width, height] in %.",
        $"« {name} » : chaque zone doit être [x, y, largeur, hauteur] en %.");
    public static string ZoneTooSmall(string name) => T(
        $"\"{name}\": zone too small or off screen, ignored.",
        $"« {name} » : zone trop petite ou hors de l'écran ignorée.");
    public static string GridOrZones(string name) => T(
        $"\"{name}\": \"grid\" or \"zones\" is required.",
        $"« {name} » : il faut \"grid\" ou \"zones\".");
    public static string ZoomCount(string name, int values, int zones) => T(
        $"\"{name}\": \"zoom\" has {values} values for {zones} zones.",
        $"« {name} » : \"zoom\" a {values} valeurs pour {zones} zones.");
    public static string ZoomOutOfRange(string name, int zoom) => T(
        $"\"{name}\": zoom {zoom} % out of range (25 to 500), ignored.",
        $"« {name} » : zoom {zoom} % hors limites (25 à 500), ignoré.");

    // Fenêtre des paramètres.
    public static string MenuSettings => T("Settings…", "Paramètres…");
    public static string SettingsTitle => T("CustomFancyZone settings", "Paramètres de CustomFancyZone");
    public static string NavLayouts => T("Layouts", "Dispositions");
    public static string NavBehavior => T("Behavior", "Comportement");
    public static string LayoutsIntro => T(
        "Pick a layout, then drag the dividers in the preview or type exact column widths in pixels.",
        "Choisis une disposition, puis fais glisser les séparateurs de l'aperçu ou tape la largeur exacte des colonnes en pixels.");
    public static string BehaviorIntro => T(
        "How the menu opens and what it shows.", "Ouverture du menu et ce qu'il affiche.");
    public static string NewLayout => T("New ▾", "Nouvelle ▾");
    public static string Duplicate => T("Duplicate", "Dupliquer");
    public static string Delete => T("Delete", "Supprimer");
    public static string MoveUp => T("Move up", "Monter");
    public static string MoveDown => T("Move down", "Descendre");
    public static string PresetTwoColumns => T("Two columns (50 / 50)", "Deux colonnes (50 / 50)");
    public static string PresetThreeColumns => T("Three columns (25 / 50 / 25)", "Trois colonnes (25 / 50 / 25)");
    public static string PresetEqualThirds => T("Three equal columns", "Trois colonnes égales");
    public static string PresetQuarters => T("Four quarters", "Quatre quarts");
    public static string CopyName(string name) => T($"{name} (copy)", $"{name} (copie)");
    public static string LayoutName => T("Name", "Nom");
    public static string TargetDisplay => T("Target display", "Écran cible");
    public static string DisplayItem(int number, Size size, bool primary, Size work) => T(
        $"Display {number}: {size.Width} × {size.Height}{(primary ? " (primary)" : "")} · work area {work.Width} × {work.Height}",
        $"Écran {number} : {size.Width} × {size.Height}{(primary ? " (principal)" : "")} · zone de travail {work.Width} × {work.Height}");
    public static string CustomDisplay => T("Custom resolution", "Résolution personnalisée");
    public static string CustomWidth => T("Width", "Largeur");
    public static string CustomHeight => T("Height", "Hauteur");
    public static string CustomTaskbar => T("Taskbar", "Barre des tâches");
    public static string ColumnWidths => T("Column widths (px)", "Largeur des colonnes (px)");
    public static string Apply => T("Apply", "Appliquer");
    public static string ColumnsHint(int total) => T(
        $"Total: {total} px. Example: {total / 4} / {total - 2 * (total / 4)} / {total / 4}",
        $"Total : {total} px. Exemple : {total / 4} / {total - 2 * (total / 4)} / {total / 4}");
    public static string NotColumns => T(
        "This layout isn't only full-height columns: applying widths replaces its zones with columns.",
        "Cette disposition n'est pas faite que de colonnes pleine hauteur : appliquer des largeurs remplace ses zones par des colonnes.");
    public static string PixelsInvalid => T(
        $"Enter 1 to {LayoutMath.MaxColumns} whole widths in pixels, separated by spaces or /.",
        $"Saisis de 1 à {LayoutMath.MaxColumns} largeurs entières en pixels, séparées par des espaces ou /.");
    public static string PixelsSum(int sum, int total) => T(
        $"These widths add up to {sum} px, they must total {total} px.",
        $"Ces largeurs font {sum} px au total, il en faut {total}.");
    public static string PixelsTooSmall => T(
        $"Each column must be at least {LayoutMath.MinZonePixels} px wide.",
        $"Chaque colonne doit faire au moins {LayoutMath.MinZonePixels} px.");
    public static string ColumnZone => "Zone";
    public static string ColumnPosition => T("Position (px)", "Position (px)");
    public static string ColumnSize => T("Size (px)", "Taille (px)");
    public static string ColumnPercent => T("Size (%)", "Taille (%)");
    public static string ColumnWindow => T("Window with gaps (px)", "Fenêtre avec écarts (px)");
    public static string ColumnZoom => "Zoom";
    public static string SelectedZone(int number) => T($"Zone {number}", $"Zone {number}");
    public static string ZoomWindow => T("Zoom the window to", "Zoomer la fenêtre à");
    public static string SplitLeftRight => T("Split left | right", "Couper gauche | droite");
    public static string SplitTopBottom => T("Split top / bottom", "Couper haut / bas");
    public static string DeleteZone => T("Delete zone", "Supprimer la zone");
    public static string ZoneTooSmallToSplit => T("This zone is too small to split.", "Cette zone est trop petite pour être coupée.");
    public static string InvalidLayout(string problem) => T(
        $"This layout has an error and is kept exactly as written: {problem} Fix it in layouts.json.",
        $"Cette disposition contient une erreur et est conservée telle qu'écrite : {problem} Corrige-la dans layouts.json.");
    public static string PreviewHint => T(
        "Drag a divider, or click it and use the arrow keys (1 px, Shift = 1 %). Click a zone to select it.",
        "Fais glisser un séparateur, ou clique-le et utilise les flèches (1 px, Maj = 1 %). Clique une zone pour la sélectionner.");
    public static string HoverDelay => T("Open delay (ms)", "Délai d'ouverture (ms)");
    public static string HoverDelayHint => T(
        "How long the mouse stays on the Maximize button before the menu opens.",
        "Temps passé sur le bouton Agrandir avant que le menu s'ouvre.");
    public static string HideDelay => T("Close delay (ms)", "Délai de fermeture (ms)");
    public static string HideDelayHint => T(
        "How long the menu stays open after the mouse leaves it.",
        "Temps pendant lequel le menu reste ouvert après que la souris l'a quitté.");
    public static string Columns => T("Thumbnails per row", "Miniatures par ligne");
    public static string TileWidth => T("Thumbnail width (px at 100 %)", "Largeur des miniatures (px à 100 %)");
    public static string ZoneGap => T("Gap around windows (px at 100 %)", "Écart autour des fenêtres (px à 100 %)");
    public static string ZoneGapHint => T(
        "0 = windows touch, like Windows. The preview and the window sizes include it.",
        "0 = fenêtres jointives, comme Windows. L'aperçu et la taille des fenêtres en tiennent compte.");
    public static string ShowPreview => T("Show the zone on screen before clicking", "Montrer la zone à l'écran avant de cliquer");
    public static string ShowNames => T("Show the hovered layout name in the menu", "Afficher le nom de la disposition survolée dans le menu");
    public static string SnapAssist => T(
        "Offer the other windows for the empty zones (Snap Assist)",
        "Proposer les autres fenêtres pour les zones vides (assistance d'ancrage)");
    public static string ShowZoomBar => T("Show the Zoom tile (− · ↺ · +)", "Afficher la vignette Zoom (− · ↺ · +)");
    public static string DebugLog => T("Detailed log in CustomFancyZone.log (troubleshooting)", "Journal détaillé dans CustomFancyZone.log (dépannage)");
    public static string OpenJson => T("Open layouts.json", "Ouvrir layouts.json");
    public static string Discard => T("Discard changes", "Annuler les modifications");
    public static string Save => T("Save", "Enregistrer");
    public static string Unsaved => T("Unsaved changes.", "Modifications non enregistrées.");
    public static string SavedStatus => T(
        "Saved and applied. The previous file is in layouts.json.bak.",
        "Enregistré et appliqué. L'ancien fichier est dans layouts.json.bak.");
    public static string SaveNote => T(
        "Saving changes only what you edited in layouts.json; your comments and formatting stay. You can still edit the file by hand.",
        "L'enregistrement ne modifie dans layouts.json que ce que tu as changé ; tes commentaires et ta mise en forme restent. Tu peux toujours modifier le fichier à la main.");
    public static string FileUnreadable(string message) => T(
        $"layouts.json can't be read ({message}). The active settings are shown; saving replaces the file (backup: layouts.json.bak).",
        $"layouts.json est illisible ({message}). Les réglages actifs sont affichés ; enregistrer remplace le fichier (copie : layouts.json.bak).");
    public static string ReloadedFromDisk => T(
        "layouts.json changed on disk and was reloaded.", "layouts.json a changé sur le disque et a été rechargé.");
    public static string AskSaveOnClose => T("Save your changes before closing?", "Enregistrer les modifications avant de fermer ?");
    public static string AskOverwrite => T(
        "layouts.json was changed outside this window after it was opened. Overwrite those changes?",
        "layouts.json a été modifié en dehors de cette fenêtre depuis son ouverture. Écraser ces modifications ?");
    public static string AskReplaceUnreadable(string error) => T(
        $"layouts.json can't be read ({error}). Saving will replace the whole file with the settings shown here, and its comments and anything you wrote by hand will be lost (the current file goes to layouts.json.bak). Replace it?",
        $"layouts.json est illisible ({error}). Enregistrer remplacera tout le fichier par les réglages affichés ici : ses commentaires et ce que tu as écrit à la main seront perdus (le fichier actuel part dans layouts.json.bak). Le remplacer ?");
    public static string SaveFailed(string message) => T($"Couldn't save: {message}", $"Enregistrement impossible : {message}");
    public static string NeedOneLayout => T("Keep at least one valid layout.", "Garde au moins une disposition valide.");
    public static string SavedFileHeader => T(
        "// CustomFancyZone, saved by the settings window. Documentation: README.md",
        "// CustomFancyZone, enregistré par la fenêtre des paramètres. Documentation : README.md");

    // Ligne de commande.
    public static string CliQuitSent => T("Quit signal sent.", "Signal d'arrêt envoyé.");
    public static string CliNoInstance => T("No running instance.", "Aucune instance en cours.");
    public static string CliUnderCursor => T("  under the cursor: ", "  sous le curseur : ");
    public static string CliRootWindow => T("  root window     : ", "  fenêtre racine  : ");
    public static string CliCustomButton => T(
        "  Maximize button drawn by the app (customButtons): ",
        "  bouton Agrandir dessiné par l'appli (customButtons) : ");
    public static string CliUnderPoint => T("UNDER THE POINT", "SOUS LE POINT");
    public static string CliElsewhere => T("elsewhere", "ailleurs");
    public static string CliPlaced(bool ok, string window, string layout, string rect) => T(
        $"{(ok ? "OK" : "FAILED")}: {window} -> \"{layout}\" {rect}",
        $"{(ok ? "OK" : "ÉCHEC")} : {window} -> « {layout} » {rect}");
    public static string CliNativeChanged => T("Setting applied (Explorer restarted).", "Réglage appliqué (Explorateur redémarré).");
    public static string CliNothingToChange => T("Nothing to change.", "Rien à changer.");
    public static string CliNoFocus => T("Can't focus the window: nothing was sent.", "Focus impossible : rien n'a été envoyé.");
    public static string CliNoWindowToOffer => T("No window to offer.", "Aucune fenêtre à proposer.");
    public static string CliAssistAt(string handle, string bounds) => T(
        $"Snap Assist {handle} at {bounds}", $"Assistance {handle} à {bounds}");
    public static string CliAssistDone => T("Snap Assist finished.", "Assistance terminée.");
    public static string CliChosen(string layout, int zone) => T(
        $"Chosen: \"{layout}\" zone {zone}", $"Choisi : « {layout} » zone {zone}");
    public static string CliHelp => T("""
        CustomFancyZone: with no argument, runs the tool in the notification area.
          --settings                   opens the settings window (starts the tool if needed)
          --check                      validates layouts.json and lists the layouts
          --hittest X Y                what Windows finds under a point (physical pixels)
          --place HWND LAYOUT ZONE     places a window (HWND as 0x… or decimal)
          --assist HWND LAYOUT ZONE [HWND…]  places a window then starts Snap Assist
                                       (HWND… = only windows offered, for tests)
          --zoom HWND +|-|0|PERCENT    zooms a window (Ctrl + / Ctrl − / Ctrl 0)
          --native off|restore         turns off / restores the Windows snap menu
          --demo [SECONDS] [LAYOUT ZONE]  shows the menu in the middle of the screen
          --quit                       closes the running instance
        """, """
        CustomFancyZone : sans argument, lance l'outil dans la zone de notification.
          --settings                   ouvre la fenêtre des paramètres (lance l'outil si besoin)
          --check                      valide layouts.json et liste les dispositions
          --hittest X Y                ce que Windows trouve sous un point (pixels physiques)
          --place HWND DISPO ZONE      place une fenêtre (HWND en 0x… ou décimal)
          --assist HWND DISPO ZONE [HWND…]  place une fenêtre puis lance l'assistance d'ancrage
                                       (HWND… = seules fenêtres proposées, pour les tests)
          --zoom HWND +|-|0|POURCENT   zoome une fenêtre (Ctrl + / Ctrl − / Ctrl 0)
          --native off|restore         désactive / rétablit le menu d'ancrage de Windows
          --demo [SECONDES] [DISPO ZONE]  affiche le menu au centre de l'écran
          --quit                       ferme l'instance en cours
        """);
}
