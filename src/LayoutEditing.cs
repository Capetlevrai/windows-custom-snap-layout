using System.Globalization;
using System.Text.Json;

namespace CustomFancyZone;

/// <summary>Zone en pourcentage de la zone de travail : x, y, largeur, hauteur (0..100).</summary>
internal readonly record struct ZonePct(double X, double Y, double W, double H)
{
    public double Right => X + W;
    public double Bottom => Y + H;
    public RectangleF ToFraction() => new((float)(X / 100), (float)(Y / 100), (float)(W / 100), (float)(H / 100));
}

/// <summary>
/// Disposition modifiée dans la fenêtre des paramètres. Une disposition non modifiée est réécrite telle quelle
/// (grille comprise) ; une disposition invalide n'est pas modifiable et est conservée telle qu'écrite.
/// </summary>
internal sealed class EditableLayout
{
    private readonly LayoutDef? _original;
    private readonly string _initialName;

    public string Name { get; set; }
    public List<ZonePct> Zones { get; } = [];
    public List<int?> Zoom { get; } = [];
    public bool Edited { get; private set; }
    public string? Problem { get; }
    public bool Invalid => Problem is not null;

    /// <summary>Position dans le tableau « layouts » du fichier lu (null = disposition créée ici).</summary>
    public int? SourceIndex { get; private init; }

    public bool NameChanged => Name != _initialName;

    private EditableLayout(string name, LayoutDef? original, string? problem)
    {
        Name = _initialName = name;
        _original = original;
        Problem = problem;
    }

    public static EditableLayout FromDef(LayoutDef def, int index)
    {
        var problems = new List<string>();
        var parsed = ConfigStore.Parse(def, index, problems);
        if (parsed is null)
        {
            var name = string.IsNullOrWhiteSpace(def.Name) ? Strings.DefaultLayoutName(index + 1) : def.Name.Trim();
            return new EditableLayout(name, def, problems.FirstOrDefault() ?? Strings.NoValidLayout) { SourceIndex = index };
        }
        var layout = new EditableLayout(parsed.Name, def, null) { SourceIndex = index };
        foreach (var z in parsed.Zones)
            layout.Zones.Add(new ZonePct(R(z.X * 100), R(z.Y * 100), R(z.Width * 100), R(z.Height * 100)));
        layout.Zoom.AddRange(parsed.Zoom);
        return layout;
    }

    public static EditableLayout Create(string name, IEnumerable<ZonePct> zones)
    {
        var layout = new EditableLayout(name, null, null) { Edited = true };
        layout.Zones.AddRange(zones);
        layout.Zoom.AddRange(layout.Zones.Select(_ => (int?)null));
        return layout;
    }

    public EditableLayout Duplicate(string name)
    {
        var copy = Create(name, Zones);
        copy.Zoom.Clear();
        copy.Zoom.AddRange(Zoom);
        return copy;
    }

    /// <summary>À appeler après toute modification des zones ou du zoom.</summary>
    public void MarkEdited()
    {
        if (!Invalid) Edited = true;
    }

    /// <summary>Ce qui doit changer dans le fichier pour cette disposition (rien si elle n'a pas été touchée).</summary>
    public JsonFileEditor.LayoutEdit ToEdit()
    {
        bool zones = SourceIndex is null || (Edited && !Invalid);
        return new JsonFileEditor.LayoutEdit(
            SourceIndex,
            SourceIndex is null || NameChanged ? Name : null,
            zones ? Zones.Select(z => new[] { R(z.X), R(z.Y), R(z.W), R(z.H) }).ToArray() : null,
            zones ? Zoom.ToArray() : null);
    }

    public LayoutDef ToDef()
    {
        if (_original is not null && (Invalid || !Edited))
        {
            var def = JsonSerializer.Deserialize<LayoutDef>(JsonSerializer.Serialize(_original))!;
            if (Name != _initialName) def.Name = Name;
            return def;
        }
        return new LayoutDef
        {
            Name = Name,
            Zones = Zones.Select(z => new[] { R(z.X), R(z.Y), R(z.W), R(z.H) }).ToArray(),
            Zoom = Zoom.Any(z => z is not null) ? Zoom.ToArray() : null,
        };
    }

    public static double R(double v) => Math.Round(v, 4);

    public override string ToString() => Name;
}

/// <summary>Calculs de la fenêtre des paramètres, sans interface : séparateurs, largeurs en pixels, découpes.</summary>
internal static class LayoutMath
{
    private const double Eps = 0.01;
    public const int MinZonePixels = 50; // WindowPlacer.ZoneRect ne descend pas en dessous
    public const int MaxColumns = 8;

    /// <summary>Séparateurs intérieurs (en %) : bords de zones qui ne sont pas au bord de l'écran.</summary>
    public static List<double> Edges(IReadOnlyList<ZonePct> zones, bool vertical)
    {
        var edges = new List<double>();
        foreach (var z in zones)
        {
            foreach (var c in vertical ? new[] { z.X, z.Right } : [z.Y, z.Bottom])
            {
                if (c > Eps && c < 100 - Eps && !edges.Any(e => Math.Abs(e - c) < Eps)) edges.Add(c);
            }
        }
        edges.Sort();
        return edges;
    }

    /// <summary>Étendue (en %) le long d'un séparateur : du haut au bas des zones qui le touchent.</summary>
    public static (double Start, double End) EdgeSpan(IReadOnlyList<ZonePct> zones, bool vertical, double c)
    {
        double start = 100, end = 0;
        foreach (var z in zones)
        {
            double a = vertical ? z.X : z.Y, b = vertical ? z.Right : z.Bottom;
            if (Math.Abs(a - c) >= Eps && Math.Abs(b - c) >= Eps) continue;
            start = Math.Min(start, vertical ? z.Y : z.X);
            end = Math.Max(end, vertical ? z.Bottom : z.Right);
        }
        return (start, end);
    }

    /// <summary>Positions permises pour un séparateur, pour que chaque zone garde au moins <paramref name="minSize"/> %.</summary>
    public static (double Min, double Max) EdgeRange(IReadOnlyList<ZonePct> zones, bool vertical, double c, double minSize)
    {
        double min = minSize, max = 100 - minSize;
        foreach (var z in zones)
        {
            double a = vertical ? z.X : z.Y, b = vertical ? z.Right : z.Bottom;
            if (Math.Abs(b - c) < Eps) min = Math.Max(min, a + minSize);
            if (Math.Abs(a - c) < Eps) max = Math.Min(max, b - minSize);
        }
        return (min, max);
    }

    /// <summary>Déplace un séparateur : les zones qui finissent ou commencent sur <paramref name="from"/> suivent.</summary>
    public static void MoveEdge(List<ZonePct> zones, bool vertical, double from, double to)
    {
        to = EditableLayout.R(to);
        for (int i = 0; i < zones.Count; i++)
        {
            var z = zones[i];
            double a = vertical ? z.X : z.Y, b = vertical ? z.Right : z.Bottom;
            if (Math.Abs(b - from) < Eps) b = to;
            else if (Math.Abs(a - from) < Eps) a = to;
            else continue;
            zones[i] = vertical
                ? z with { X = a, W = EditableLayout.R(b - a) }
                : z with { Y = a, H = EditableLayout.R(b - a) };
        }
    }

    /// <summary>Arrondit une position (en %) au pixel le plus proche de la zone de travail visée.</summary>
    public static double SnapToPixel(double pct, int length) =>
        length <= 0 ? pct : EditableLayout.R(Math.Round(pct * length / 100) * 100 / length);

    /// <summary>Taille minimale d'une zone, en %, pour la longueur donnée (en pixels).</summary>
    public static double MinSize(int length) => Math.Max(1, MinZonePixels * 100.0 / Math.Max(1, length));

    /// <summary>Largeurs en pixels si la disposition n'est faite que de colonnes pleine hauteur, sinon null.</summary>
    public static int[]? ColumnPixels(IReadOnlyList<ZonePct> zones, int width)
    {
        if (zones.Count == 0 || zones.Any(z => z.Y > Eps || z.Bottom < 100 - Eps)) return null;
        var sorted = zones.OrderBy(z => z.X).ToList();
        double edge = 0;
        foreach (var z in sorted)
        {
            if (Math.Abs(z.X - edge) >= Eps) return null;
            edge = z.Right;
        }
        if (Math.Abs(edge - 100) >= Eps) return null;

        var result = new int[sorted.Count];
        for (int i = 0; i < sorted.Count; i++)
            result[i] = Px(sorted[i].Right, width) - Px(sorted[i].X, width);
        return result;
    }

    public static bool TryParsePixels(string text, out int[] widths)
    {
        widths = [];
        var parts = text.Split([' ', '/', ',', ';', '|', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 1 or > MaxColumns) return false;
        var values = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i].EndsWith("px", StringComparison.OrdinalIgnoreCase) ? parts[i][..^2] : parts[i];
            if (!int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out values[i]) || values[i] <= 0)
                return false;
        }
        widths = values;
        return true;
    }

    /// <summary>Colonnes pleine hauteur dont les largeurs sont proportionnelles à <paramref name="widths"/>.</summary>
    public static List<ZonePct> ColumnsFromPixels(IReadOnlyList<int> widths)
    {
        double total = widths.Sum();
        var zones = new List<ZonePct>();
        int start = 0;
        for (int i = 0; i < widths.Count; i++)
        {
            int end = start + widths[i];
            double x = EditableLayout.R(start * 100 / total);
            double right = i == widths.Count - 1 ? 100 : EditableLayout.R(end * 100 / total);
            zones.Add(new ZonePct(x, 0, EditableLayout.R(right - x), 100));
            start = end;
        }
        return zones;
    }

    /// <summary>Coupe une zone en deux (gauche / droite ou haut / bas), au pixel près. Faux si elle est trop petite.</summary>
    public static bool Split(List<ZonePct> zones, List<int?> zoom, int index, bool leftRight, Size work)
    {
        var z = zones[index];
        int length = leftRight ? work.Width : work.Height;
        double start = leftRight ? z.X : z.Y, size = leftRight ? z.W : z.H;
        double mid = SnapToPixel(start + size / 2, length);
        double min = MinSize(length);
        if (mid - start < min || start + size - mid < min) return false;

        var (first, second) = leftRight
            ? (z with { W = EditableLayout.R(mid - z.X) }, z with { X = mid, W = EditableLayout.R(z.Right - mid) })
            : (z with { H = EditableLayout.R(mid - z.Y) }, z with { Y = mid, H = EditableLayout.R(z.Bottom - mid) });
        zones[index] = first;
        zones.Insert(index + 1, second);
        zoom.Insert(index + 1, zoom[index]);
        return true;
    }

    public static int Px(double pct, int length) => (int)Math.Round(pct / 100 * length);

    public static IReadOnlyList<(string Name, ZonePct[] Zones)> Presets() =>
    [
        (Strings.PresetTwoColumns, [new(0, 0, 50, 100), new(50, 0, 50, 100)]),
        (Strings.PresetThreeColumns, [new(0, 0, 25, 100), new(25, 0, 50, 100), new(75, 0, 25, 100)]),
        (Strings.PresetEqualThirds, ColumnsFromPixels([1, 1, 1]).ToArray()),
        (Strings.PresetQuarters, [new(0, 0, 50, 50), new(50, 0, 50, 50), new(0, 50, 50, 50), new(50, 50, 50, 50)]),
    ];
}
