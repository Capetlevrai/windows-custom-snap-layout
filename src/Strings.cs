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
