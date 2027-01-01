using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One volcano level as a text map. Rows run from the far edge (+Z) to the near edge, columns from -X to +X.
/// # lava or rock, . slab, S start, E exit, k crate, x collapsing slab, 1 1 circle pads, 2 2 square pads,
/// a b c plates, t u timed switches, l m beam cells (a post stands at each end of the line), r rings of the lock.
/// The matching capital letter is the door each of them opens.
/// </summary>
public sealed class VolcanoLevelMap
{
    public readonly int Level;
    public readonly string[] Rows;
    public float OpenDuration = 1.5f;
    public float CollapseDelay = 1f;
    public float TimeLimit = 120f;

    /// <summary>Lower-case link letters in colour order: cyan, magenta, amber. '-' skips a colour.</summary>
    public readonly string Colors;

    public VolcanoLevelMap(int level, string colors, params string[] rows)
    {
        Level = level;
        Colors = colors;
        Rows = rows;
    }

    public bool HasLock => string.Concat(Rows).IndexOf('r') >= 0;

    public char this[Vector2Int cell]
    {
        get
        {
            int column = cell.x + Rows[0].Length / 2;
            int row = Rows.Length / 2 - cell.y;
            return row >= 0 && row < Rows.Length && column >= 0 && column < Rows[0].Length ? Rows[row][column] : '#';
        }
    }

    public bool IsOpen(Vector2Int cell)
    {
        return this[cell] != '#';
    }

    public int ColorOf(char link)
    {
        return Colors.IndexOf(char.ToLowerInvariant(link));
    }

    public IEnumerable<Vector2Int> Cells()
    {
        for (int row = 0; row < Rows.Length; row++)
        {
            for (int column = 0; column < Rows[0].Length; column++)
            {
                if (Rows[row][column] != '#')
                {
                    yield return new Vector2Int(column - Rows[0].Length / 2, Rows.Length / 2 - row);
                }
            }
        }
    }

    /// <summary>Blocked cells next to a walkable one, without the beam posts, which block on their own.</summary>
    public IEnumerable<Vector2Int> Edges()
    {
        var seen = new HashSet<Vector2Int>();
        foreach (char beam in "lm")
        {
            Vector2Int from, to;
            if (Beam(beam, out from, out to))
            {
                seen.Add(from);
                seen.Add(to);
            }
        }

        foreach (Vector2Int cell in Cells())
        {
            foreach (Vector2Int side in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right })
            {
                if (!IsOpen(cell + side) && seen.Add(cell + side))
                {
                    yield return cell + side;
                }
            }
        }
    }

    /// <summary>Post cells at both ends of a beam: across the corridor for one cell, along the line for more.</summary>
    public bool Beam(char beam, out Vector2Int from, out Vector2Int to)
    {
        var cells = new List<Vector2Int>();
        foreach (Vector2Int cell in Cells())
        {
            if (this[cell] == beam)
            {
                cells.Add(cell);
            }
        }

        from = to = Vector2Int.zero;
        if (cells.Count == 0)
        {
            return false;
        }

        Vector2Int first = cells[0], last = cells[cells.Count - 1];
        bool alongX = cells.Count > 1 ? first.y == last.y : !IsOpen(first + Vector2Int.left) && !IsOpen(first + Vector2Int.right);
        Vector2Int step = alongX ? Vector2Int.right : Vector2Int.down;
        from = first - step;
        to = last + step;
        return true;
    }

    /// <summary>Board rectangle around every cell and post.</summary>
    public Rect Bounds()
    {
        float x0 = 99f, x1 = -99f, z0 = 99f, z1 = -99f;
        foreach (Vector2Int cell in Cells())
        {
            x0 = Mathf.Min(x0, cell.x - 0.5f);
            x1 = Mathf.Max(x1, cell.x + 0.5f);
            z0 = Mathf.Min(z0, cell.y - 0.5f);
            z1 = Mathf.Max(z1, cell.y + 0.5f);
        }

        return Rect.MinMaxRect(x0, z0, x1, z1);
    }
}

/// <summary>Layouts of the volcano levels. Every one needs both clones; the solutions are in VolcanoLevelTests.</summary>
public static class VolcanoLevelMaps
{
    public static readonly VolcanoLevelMap[] All =
    {
        new VolcanoLevelMap(31, "abc",
            "###...#",
            "...a.S#",
            "b...###",
            ".#####E",
            "B#.###C",
            "...###.",
            "##.A.c."),
        new VolcanoLevelMap(32, "ab",
            "x1#####",
            "####EA.",
            "#1..##B",
            "#.#..a.",
            "..###.#",
            "..b#...",
            ".####S#"),
        new VolcanoLevelMap(33, "ab",
            "x..#E##",
            ".#S#A#.",
            "..##...",
            "#x###..",
            "#.###.#",
            "#b.Ba.#",
            "..##.##"),
        new VolcanoLevelMap(34, "abt",
            "#####a#",
            "##....#",
            "#####.#",
            "...tB.#",
            "T##.###",
            ".##..#.",
            "bAE#..S") { OpenDuration = 2.5f },
        new VolcanoLevelMap(35, "al",
            "EL.#.##",
            "##.#1l#",
            "...#A#.",
            "#..#.a.",
            ".k####.",
            "#.###S.",
            "1.###.."),
        new VolcanoLevelMap(36, "abl",
            "..B..kb",
            "#.###..",
            "....#a.",
            ".##l#..",
            "###A#.#",
            "###L#S.",
            "###.E#."),
        new VolcanoLevelMap(37, "alm",
            "#.#..##",
            "#a#S###",
            "#.#l##.",
            "#k#k.m.",
            "..M..#L",
            "######.",
            "###EA.."),
        new VolcanoLevelMap(38, "a",
            "#..A1E#",
            "##R####",
            "...r.r.",
            "##..##.",
            "#.#.##r",
            "#.#.a.#",
            "#1##..S"),
        new VolcanoLevelMap(39, "l-t",
            "1.#r..1",
            "####T#r",
            "E#.#.##",
            "R#t#.k#",
            ".#.#..#",
            ".lS#L##",
            "##.....") { OpenDuration = 2.5f },
        new VolcanoLevelMap(40, "l-a",
            "##.###.",
            "...l##.",
            "##.###.",
            ".Rk.S#1",
            "A#..a.#",
            "E##L###",
            "#rr1###"),
    };
}
