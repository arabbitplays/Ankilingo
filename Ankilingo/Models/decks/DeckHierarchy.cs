using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Ankilingo.Models.collection;

/// <summary>
/// Builds the implicit deck tree from hierarchical deck names.
/// </summary>
/// <remarks>
/// Anki encodes deck paths with a separator: modern Anki databases use the ASCII
/// unit separator <c>U+001F</c> (as seen in this app's database, e.g.
/// <c>Sp. Duoligo Sec. 1␟Unit 1 Lektion 1</c>), while older collections use
/// <c>::</c>. Both are treated as parent/child separators. A deck can be both a
/// real deck with its own cards and a parent of further decks.
/// </remarks>
public static class DeckHierarchy
{
    /// <summary>Canonical separator used for internally built paths.</summary>
    public const char Separator = '\x1f';

    private const string LegacySeparator = "::";

    /// <summary>Splits a full deck name into its path segments, without parent prefixes.</summary>
    public static IReadOnlyList<string> GetSegments(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return Array.Empty<string>();
        }

        string normalized = fullName.Replace(LegacySeparator, Separator.ToString(), StringComparison.Ordinal);
        string[] segments = normalized
            .Split(Separator)
            .Select(segment => segment.Trim())
            .Where(segment => segment.Length > 0)
            .ToArray();

        return segments.Length > 0 ? segments : [fullName.Trim()];
    }

    /// <summary>Returns only the last segment of a deck name (the name without its parent prefix).</summary>
    public static string GetShortName(string? fullName)
    {
        IReadOnlyList<string> segments = GetSegments(fullName);
        return segments.Count > 0 ? segments[^1] : (fullName ?? string.Empty);
    }

    /// <summary>Returns a readable full deck path for display (segments joined with " / ").</summary>
    public static string GetDisplayName(string? fullName)
    {
        IReadOnlyList<string> segments = GetSegments(fullName);
        return segments.Count > 0 ? string.Join(" / ", segments) : (fullName ?? string.Empty);
    }

    /// <summary>
    /// Builds the sorted tree for the given decks. The returned root is a synthetic
    /// node whose <see cref="DeckHierarchyNode.Children"/> are the top-level decks.
    /// Children at every level are sorted lexicographically by their short name.
    /// </summary>
    public static DeckHierarchyNode BuildTree(IEnumerable<Deck> decks)
    {
        ArgumentNullException.ThrowIfNull(decks);

        var root = new DeckHierarchyNode(string.Empty, string.Empty);
        var byPath = new Dictionary<string, DeckHierarchyNode>(StringComparer.Ordinal);

        foreach (Deck deck in decks)
        {
            IReadOnlyList<string> segments = GetSegments(deck.Name);
            if (segments.Count == 0)
            {
                continue;
            }

            DeckHierarchyNode parent = root;
            var path = new StringBuilder();

            for (int i = 0; i < segments.Count; i++)
            {
                if (i > 0)
                {
                    path.Append(Separator);
                }

                path.Append(segments[i]);
                string pathKey = path.ToString();

                if (!byPath.TryGetValue(pathKey, out DeckHierarchyNode? node))
                {
                    node = new DeckHierarchyNode(segments[i], pathKey)
                    {
                        Parent = parent
                    };
                    parent.Children.Add(node);
                    byPath[pathKey] = node;
                }

                parent = node;
            }

            // The final node is the real deck. An intermediate node can also carry
            // a deck when a parent deck exists alongside its children.
            parent.Deck = deck;
        }

        SortRecursively(root);
        return root;
    }

    private static void SortRecursively(DeckHierarchyNode node)
    {
        List<DeckHierarchyNode> sorted = node.Children
            .OrderBy(child => child.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        node.Children.Clear();
        node.Children.AddRange(sorted);

        foreach (DeckHierarchyNode child in node.Children)
        {
            SortRecursively(child);
        }
    }
}

/// <summary>A node in the implicit deck tree. May be a real deck, a virtual folder, or both.</summary>
public sealed class DeckHierarchyNode
{
    public DeckHierarchyNode(string name, string path)
    {
        Name = name;
        Path = path;
    }

    /// <summary>Short name (last path segment) shown in the tree.</summary>
    public string Name { get; }

    /// <summary>Canonical full path, used as a stable identity for expansion state.</summary>
    public string Path { get; }

    /// <summary>The real deck when this node corresponds to one; otherwise null (a virtual folder).</summary>
    public Deck? Deck { get; set; }

    public DeckHierarchyNode? Parent { get; set; }

    public List<DeckHierarchyNode> Children { get; } = new();

    public bool HasChildren => Children.Count > 0;

    /// <summary>Number of real decks in this node's subtree (including this node when it is a deck).</summary>
    public int CountDecksInSubtree()
    {
        int count = Deck is not null ? 1 : 0;
        foreach (DeckHierarchyNode child in Children)
        {
            count += child.CountDecksInSubtree();
        }

        return count;
    }
}
