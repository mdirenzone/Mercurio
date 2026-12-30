using System.Text.Json;

namespace Dem.Json;

/// <summary>
/// Forma comune a più documenti di esempio: proprietà e livelli presenti in almeno uno.
/// Un elemento che in un file è un elenco e in un altro un oggetto singolo vale come elenco.
/// </summary>
internal sealed class Shape
{
    private readonly Dictionary<string, Shape> _byName = new(StringComparer.Ordinal);
    private readonly List<string> _names = [];

    public Shape? Item { get; private set; }

    public bool IsArray { get; private set; }

    public bool IsLeaf { get; private set; }

    public bool IsObject => _names.Count > 0;

    /// <summary>Elementi dell'elenco più lungo.</summary>
    public int MaxItems { get; private set; }

    public IEnumerable<(string Name, Shape Node)> Properties => _names.Select(name => (name, _byName[name]));

    public static Shape Of(IEnumerable<JsonElement> documents)
    {
        var shape = new Shape();
        foreach (var document in documents)
        {
            shape.Add(document);
        }

        return shape;
    }

    /// <summary>Quello che si incontra ripetendo l'elemento: l'elemento dell'elenco oppure l'oggetto singolo.</summary>
    public Shape Element => IsArray ? Item ?? new Shape() : this;

    public Shape? Find(JsonPointer pointer)
    {
        var current = this;
        foreach (var segment in pointer.Segments)
        {
            if (current._byName.TryGetValue(segment, out var next))
            {
                current = next;
            }
            else if (current is { IsArray: true, Item: { } item } && segment.All(char.IsAsciiDigit))
            {
                current = item;
            }
            else
            {
                return null;
            }
        }

        return current;
    }

    private void Add(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                IsArray = true;
                MaxItems = Math.Max(MaxItems, element.GetArrayLength());
                Item ??= new Shape();
                foreach (var item in element.EnumerateArray())
                {
                    Item.Add(item);
                }

                break;
            case JsonValueKind.Object when IsArray:
                Item!.Add(element);
                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (!_byName.TryGetValue(property.Name, out var child))
                    {
                        _byName[property.Name] = child = new Shape();
                        _names.Add(property.Name);
                    }

                    child.Add(property.Value);
                }

                break;
            case JsonValueKind.Null or JsonValueKind.Undefined:
                break;
            default:
                IsLeaf = true;
                break;
        }
    }
}
