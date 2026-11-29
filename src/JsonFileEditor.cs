using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CustomFancyZone;

/// <summary>
/// Modifie layouts.json sur place : seules les valeurs changées sont remplacées. Les commentaires, la mise en forme,
/// l'ordre des clés, les dispositions non modifiées et les clés inconnues restent tels que l'utilisateur les a écrits.
/// </summary>
internal static class JsonFileEditor
{
    /// <summary>
    /// Disposition voulue, dans l'ordre final. <paramref name="Source"/> : position dans le tableau d'origine
    /// (null = nouvelle). <paramref name="Name"/> : nouveau nom (null = inchangé). <paramref name="Zones"/> : nouvelles
    /// zones en % (null = inchangées) ; <paramref name="Zoom"/> n'est pris en compte qu'avec des zones.
    /// </summary>
    public sealed record LayoutEdit(int? Source, string? Name, double[][]? Zones, int?[]? Zoom);

    private sealed record Prop(string Key, int KeyStart, int ValueStart, int ValueEnd);

    private sealed class Element
    {
        public int Start, End;
        public List<Prop>? Props; // null si l'élément n'est pas un objet
    }

    private sealed record Edit(int Start, int End, string Text);

    private static readonly JsonSerializerOptions LiteralOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Applique les changements au texte du fichier. <paramref name="settings"/> : clé → valeur JSON déjà écrite.
    /// <paramref name="layouts"/> : null = tableau des dispositions inchangé.
    /// </summary>
    public static string Apply(string text, IReadOnlyList<KeyValuePair<string, string>> settings, IReadOnlyList<LayoutEdit>? layouts)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        string nl = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var reader = new Utf8JsonReader(bytes, new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException(Strings.EmptyFile);
        int rootOpen = (int)reader.TokenStartIndex;
        var rootProps = ReadObject(ref reader, bytes, out _, layoutsArray: true,
            out var elements, out int arrayOpen, out int arrayClose);

        string indent = rootProps.Count > 0 ? IndentOf(bytes, rootProps[0].KeyStart) : "  ";
        var edits = new List<Edit>();
        var inserts = new StringBuilder();

        foreach (var (key, literal) in settings)
        {
            var prop = rootProps.LastOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (prop is not null) edits.Add(new Edit(prop.ValueStart, prop.ValueEnd, literal));
            else inserts.Append(Insertion(rootProps.Count > 0 || inserts.Length > 0, nl, indent, key, literal));
        }

        if (layouts is not null && !IsUnchanged(layouts, elements))
        {
            string itemIndent = elements is { Count: > 0 } ? IndentOf(bytes, elements[0].Start) : indent + indent;
            if (elements is null)
            {
                var items = layouts.Select(l => NewLayoutJson(l));
                string array = "[" + nl + string.Join("," + nl, items.Select(i => itemIndent + i)) + nl + indent + "]";
                inserts.Append(Insertion(rootProps.Count > 0 || inserts.Length > 0, nl, indent, "layouts", array));
            }
            else if (layouts.Count == elements.Count && layouts.Select((l, i) => l.Source == i).All(same => same))
            {
                // Même ordre : chaque disposition modifiée est corrigée sur place, le reste ne bouge pas.
                for (int i = 0; i < layouts.Count; i++) edits.AddRange(ElementEdits(bytes, elements[i], layouts[i]));
            }
            else
            {
                // Ordre changé, ajouts, suppressions : on recompose le tableau à partir des morceaux d'origine
                // (chaque disposition garde les commentaires écrits au-dessus d'elle).
                var leads = new string[elements.Count];
                var beforeComma = new string[elements.Count];
                var tails = new string[elements.Count];
                int cursor = arrayOpen + 1;
                for (int i = 0; i < elements.Count; i++)
                {
                    leads[i] = Slice(bytes, cursor, elements[i].Start);
                    beforeComma[i] = tails[i] = "";
                    int comma = FindComma(bytes, elements[i].End, arrayClose);
                    cursor = comma >= 0 ? comma + 1 : elements[i].End;
                    if (comma < 0) continue;
                    // Ce qui est écrit entre « } » et la virgule, puis un commentaire « // … » sur la même ligne
                    // après la virgule, appartiennent à cet élément.
                    beforeComma[i] = Slice(bytes, elements[i].End, comma);
                    int j = cursor;
                    while (j < arrayClose && bytes[j] is (byte)' ' or (byte)'\t') j++;
                    if (j + 1 < arrayClose && bytes[j] == (byte)'/' && bytes[j + 1] == (byte)'/')
                    {
                        while (j < arrayClose && bytes[j] is not ((byte)'\r' or (byte)'\n')) j++;
                        tails[i] = Slice(bytes, cursor, j);
                        cursor = j;
                    }
                }
                string trailing = Slice(bytes, cursor, arrayClose);
                var body = new StringBuilder();
                for (int k = 0; k < layouts.Count; k++)
                {
                    var l = layouts[k];
                    string tail = "";
                    if (l.Source is int s && s >= 0 && s < elements.Count)
                    {
                        body.Append(leads[s]);
                        body.Append(Patch(bytes, elements[s].Start, elements[s].End, ElementEdits(bytes, elements[s], l)));
                        body.Append(beforeComma[s]);
                        tail = tails[s];
                    }
                    else
                    {
                        body.Append(nl).Append(itemIndent).Append(NewLayoutJson(l));
                    }
                    if (k < layouts.Count - 1) body.Append(',');
                    body.Append(tail);
                }
                if (elements.Count == 0) trailing = nl + indent;
                body.Append(trailing);
                edits.Add(new Edit(arrayOpen + 1, arrayClose, body.ToString()));
            }
        }

        if (inserts.Length > 0)
        {
            int at = rootProps.Count > 0 ? rootProps[^1].ValueEnd : rootOpen + 1;
            if (rootProps.Count == 0) inserts.Append(nl);
            edits.Add(new Edit(at, at, inserts.ToString()));
        }
        return Patch(bytes, 0, bytes.Length, edits);
    }

    private static bool IsUnchanged(IReadOnlyList<LayoutEdit> layouts, List<Element>? elements) =>
        elements is not null && layouts.Count == elements.Count &&
        layouts.Select((l, i) => l.Source == i && l.Name is null && l.Zones is null).All(same => same);

    private static string Insertion(bool afterProperty, string nl, string indent, string key, string literal) =>
        (afterProperty ? "," : "") + nl + indent + Literal(key) + ": " + literal;

    /// <summary>Lit un objet (le jeton courant est son « { ») et renvoie ses propriétés avec leurs positions.</summary>
    private static List<Prop> ReadObject(ref Utf8JsonReader reader, byte[] bytes, out int close, bool layoutsArray,
        out List<Element>? elements, out int arrayOpen, out int arrayClose)
    {
        var props = new List<Prop>();
        elements = null;
        arrayOpen = arrayClose = -1;
        close = -1;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                close = (int)reader.TokenStartIndex;
                return props;
            }
            string key = reader.GetString() ?? "";
            int keyStart = (int)reader.TokenStartIndex;
            reader.Read();
            int valueStart = (int)reader.TokenStartIndex;
            if (layoutsArray && reader.TokenType == JsonTokenType.StartArray &&
                key.Equals("layouts", StringComparison.OrdinalIgnoreCase))
            {
                // Dernière occurrence gagnante, comme à la lecture.
                elements = [];
                arrayOpen = valueStart;
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    var e = new Element { Start = (int)reader.TokenStartIndex };
                    if (reader.TokenType == JsonTokenType.StartObject)
                        e.Props = ReadObject(ref reader, bytes, out _, layoutsArray: false, out _, out _, out _);
                    else
                        reader.Skip();
                    e.End = (int)reader.BytesConsumed;
                    elements.Add(e);
                }
                arrayClose = (int)reader.TokenStartIndex;
            }
            else
            {
                reader.Skip();
            }
            props.Add(new Prop(key, keyStart, valueStart, (int)reader.BytesConsumed));
        }
        throw new JsonException(Strings.EmptyFile);
    }

    /// <summary>Changements à apporter à une disposition d'origine (vide si elle ne change pas).</summary>
    private static List<Edit> ElementEdits(byte[] bytes, Element e, LayoutEdit l)
    {
        var edits = new List<Edit>();
        if (e.Props is null || (l.Name is null && l.Zones is null)) return edits;
        var props = e.Props;
        Prop? Find(string key) => props.LastOrDefault(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        var pending = new List<(string Key, string Literal)>();
        var removed = new HashSet<Prop>();

        void Set(string key, string literal)
        {
            if (Find(key) is Prop p) edits.Add(new Edit(p.ValueStart, p.ValueEnd, literal));
            else pending.Add((key, literal));
        }

        void Remove(string key) =>
            removed.UnionWith(props.Where(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase)));

        if (l.Name is not null) Set("name", Literal(l.Name));
        if (l.Zones is not null)
        {
            Set("zones", ZonesLiteral(l.Zones));
            Remove("grid");
            if (l.Zoom is not null && l.Zoom.Any(z => z is not null)) Set("zoom", ZoomLiteral(l.Zoom));
            else Remove("zoom");
        }

        // Clés supprimées, par suites contiguës, avec une virgule. Les commentaires autour (au-dessus de la clé
        // suivante, après la valeur précédente) restent en place.
        int objectEnd = e.End - 1;
        int firstRemoval = -1;
        for (int i = 0; i < props.Count; i++)
        {
            if (!removed.Contains(props[i])) continue;
            int last = i;
            while (last + 1 < props.Count && removed.Contains(props[last + 1])) last++;
            int start = LineStartIfBlank(bytes, props[i].KeyStart);
            int comma = FindComma(bytes, props[last].ValueEnd, last + 1 < props.Count ? props[last + 1].KeyStart : objectEnd);
            if (comma >= 0)
            {
                int end = comma + 1;
                while (end < objectEnd && bytes[end] is (byte)' ' or (byte)'\t') end++;
                if (start < props[i].KeyStart && end < objectEnd && bytes[end] is (byte)'\r' or (byte)'\n')
                    end += bytes[end] == (byte)'\r' && end + 1 < objectEnd && bytes[end + 1] == (byte)'\n' ? 2 : 1;
                else start = props[i].KeyStart;
                edits.Add(new Edit(start, end, ""));
                if (firstRemoval < 0) firstRemoval = start;
            }
            else
            {
                // Dernières clés, sans virgule après : on retire celle qui précède.
                int before = i > 0 ? FindComma(bytes, props[i - 1].ValueEnd, props[i].KeyStart) : -1;
                if (before >= 0) edits.Add(new Edit(before, before + 1, ""));
                int floor = before >= 0 ? before + 1 : e.Start + 1;
                if (start < props[i].KeyStart)
                {
                    // Clé seule sur sa ligne : la ligne entière disparaît.
                    if (start > floor && bytes[start - 1] == (byte)'\n') start--;
                    if (start > floor && bytes[start - 1] == (byte)'\r') start--;
                }
                else
                {
                    while (start > floor && bytes[start - 1] is (byte)' ' or (byte)'\t') start--;
                }
                edits.Add(new Edit(start, props[last].ValueEnd, ""));
                if (firstRemoval < 0) firstRemoval = start;
            }
            i = last;
        }

        if (pending.Count > 0)
        {
            string text = string.Join(", ", pending.Select(p => Literal(p.Key) + ": " + p.Literal));
            var survivors = props.Where(p => !removed.Contains(p)).ToList();
            if (survivors.Count > 0)
                edits.Add(new Edit(survivors[^1].ValueEnd, survivors[^1].ValueEnd, ", " + text));
            else if (props.Count > 0)
                // Toutes les clés partent : on écrit au début de ce qui est retiré (avant, l'ajout serait avalé).
                edits.Add(new Edit(firstRemoval >= 0 ? firstRemoval : props[0].KeyStart, firstRemoval >= 0 ? firstRemoval : props[0].KeyStart,
                    firstRemoval >= 0 && firstRemoval < props[0].KeyStart ? " " + text : text));
            else
                edits.Add(new Edit(e.Start + 1, e.Start + 1, " " + text + " "));
        }
        return edits;
    }

    /// <summary>Nouvelle disposition, sur une ligne comme dans le fichier par défaut.</summary>
    private static string NewLayoutJson(LayoutEdit l)
    {
        var text = new StringBuilder("{ \"name\": ").Append(Literal(l.Name ?? ""));
        text.Append(", \"zones\": ").Append(ZonesLiteral(l.Zones ?? []));
        if (l.Zoom is not null && l.Zoom.Any(z => z is not null)) text.Append(", \"zoom\": ").Append(ZoomLiteral(l.Zoom));
        return text.Append(" }").ToString();
    }

    public static string Literal(string value) => JsonSerializer.Serialize(value, LiteralOptions);

    public static string Number(double value) => Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture);

    private static string ZonesLiteral(double[][] zones) =>
        "[" + string.Join(", ", zones.Select(z => "[" + string.Join(", ", z.Select(Number)) + "]")) + "]";

    private static string ZoomLiteral(int?[] zoom) =>
        "[" + string.Join(", ", zoom.Select(z => z is int v ? v.ToString(CultureInfo.InvariantCulture) : "null")) + "]";

    /// <summary>Position de la virgule qui suit un élément (espaces et commentaires sautés), ou -1.</summary>
    private static int FindComma(byte[] b, int from, int limit)
    {
        int i = from;
        while (i < limit)
        {
            byte c = b[i];
            if (c == (byte)',') return i;
            if (c is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') { i++; continue; }
            if (c == (byte)'/' && i + 1 < limit && b[i + 1] == (byte)'/')
            {
                while (i < limit && b[i] != (byte)'\n') i++;
                continue;
            }
            if (c == (byte)'/' && i + 1 < limit && b[i + 1] == (byte)'*')
            {
                i += 2;
                while (i + 1 < limit && !(b[i] == (byte)'*' && b[i + 1] == (byte)'/')) i++;
                i += 2;
                continue;
            }
            return -1;
        }
        return -1;
    }

    /// <summary>Début de la ligne de <paramref name="at"/> s'il n'y a que des espaces avant, sinon <paramref name="at"/>.</summary>
    private static int LineStartIfBlank(byte[] b, int at)
    {
        int start = at;
        while (start > 0 && b[start - 1] is (byte)' ' or (byte)'\t') start--;
        return start == 0 || b[start - 1] == (byte)'\n' ? start : at;
    }

    /// <summary>Espaces en début de la ligne qui contient <paramref name="at"/>.</summary>
    private static string IndentOf(byte[] b, int at)
    {
        int start = at;
        while (start > 0 && b[start - 1] != (byte)'\n') start--;
        int end = start;
        while (end < at && b[end] is (byte)' ' or (byte)'\t') end++;
        return end == at ? Encoding.UTF8.GetString(b, start, end - start) : "  ";
    }

    private static string Slice(byte[] b, int start, int end) => Encoding.UTF8.GetString(b, start, end - start);

    /// <summary>Texte de [start, end) avec les remplacements (positions absolues) appliqués.</summary>
    private static string Patch(byte[] b, int start, int end, List<Edit> edits)
    {
        var text = new StringBuilder();
        int cursor = start;
        foreach (var e in edits.OrderBy(e => e.Start).ThenBy(e => e.End))
        {
            if (e.Start < cursor) continue; // chevauchement : ne peut pas arriver, sécurité
            text.Append(Slice(b, cursor, e.Start)).Append(e.Text);
            cursor = e.End;
        }
        return text.Append(Slice(b, cursor, end)).ToString();
    }
}
