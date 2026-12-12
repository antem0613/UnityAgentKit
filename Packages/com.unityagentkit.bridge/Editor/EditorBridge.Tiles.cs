using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
#if AGENTKIT_TILEMAP
using UnityEngine.Tilemaps;
#endif

namespace UnityAgentKit.Editor
{
    /// <summary>
    /// Tilemap を塗る・読む（Tilemap モジュールがあるときだけ）。
    /// <list type="bullet">
    /// <item><c>tile-set &lt;target&gt; &lt;Tilemap のパス&gt; &lt;タイル | null&gt; &lt;x,y&gt; [x2,y2]</c>: 1 マスか、四角の範囲を塗る（null で消す）。</item>
    /// <item><c>tile-rows &lt;target&gt; &lt;Tilemap のパス&gt; &lt;左上 x,y&gt; &lt;凡例&gt; &lt;行&gt;...</c>: 文字の行で塗る。凡例は <c>#=Assets/Tiles/Ground.asset;^=Assets/Tiles/Spike.asset</c>。'.' は消す、'_' はそのまま（引数の頭の空白は送るときに落ちるので、空白ではなく '_' を使う）。行は上から、y が 1 ずつ下がる。</item>
    /// <item><c>tile-get &lt;target&gt; &lt;Tilemap のパス&gt; [凡例]</c>: 塗ってある範囲と、上からの行（凡例の文字。凡例に無いタイルは ?）。</item>
    /// </list>
    /// </summary>
    public static partial class EditorBridge
    {
        static string TileCommand(string command, List<string> args)
        {
#if AGENTKIT_TILEMAP
            return command switch
            {
                "tile-set" => WithTarget(args, 4, "tile-set <target> <tilemap path> <tile asset|null> <x,y> [x2,y2]", true, TileSet),
                "tile-rows" => WithTarget(args, 5, "tile-rows <target> <tilemap path> <x,y top-left> <legend c=asset;...> <row>...", true, TileRows),
                _ => WithTarget(args, 2, "tile-get <target> <tilemap path> [legend]", false, TileGet),
            };
#else
            throw new EditException("the Tilemap module (com.unity.modules.tilemap) is not in this project");
#endif
        }

#if AGENTKIT_TILEMAP
        static Tilemap TilemapAt(EditTarget target, string path)
        {
            var tm = target.Find(path).GetComponent<Tilemap>();
            if (tm == null) throw new EditException($"{path} has no Tilemap (add one: component <target> {path} Tilemap)");
            return tm;
        }

        static TileBase LoadTile(string spec)
        {
            if (spec == "null" || spec == ".") return null;
            var t = AssetDatabase.LoadAssetAtPath<TileBase>(spec);
            if (t == null) throw new EditException($"tile asset not found: {spec}");
            return t;
        }

        static Vector3Int Cell(string s)
        {
            var p = s.Split(',');
            if (p.Length < 2) throw new EditException($"cell must be x,y: {s}");
            return new Vector3Int(int.Parse(p[0], CultureInfo.InvariantCulture), int.Parse(p[1], CultureInfo.InvariantCulture), 0);
        }

        static Dictionary<char, string> Legend(string spec)
        {
            var d = new Dictionary<char, string>();
            foreach (var part in spec.Split(';'))
            {
                if (part.Length < 3 || part[1] != '=') throw new EditException($"legend entry must be c=asset: {part}");
                d[part[0]] = part.Substring(2);
            }
            return d;
        }

        static string TileSet(EditTarget target, List<string> args)
        {
            var tm = TilemapAt(target, args[1]);
            var tile = LoadTile(args[2]);
            var a = Cell(args[3]);
            var b = args.Count > 4 ? Cell(args[4]) : a;
            int n = 0;
            for (int y = Mathf.Min(a.y, b.y); y <= Mathf.Max(a.y, b.y); y++)
                for (int x = Mathf.Min(a.x, b.x); x <= Mathf.Max(a.x, b.x); x++) { tm.SetTile(new Vector3Int(x, y, 0), tile); n++; }
            EditorUtility.SetDirty(tm);
            return $"{(tile == null ? "cleared" : "set")} {n} cell(s) of {args[1]}{(tile != null ? " to " + tile.name : "")}{RebuildColliders(tm)}";
        }

        static string TileRows(EditTarget target, List<string> args)
        {
            var tm = TilemapAt(target, args[1]);
            var origin = Cell(args[2]);
            var legend = Legend(args[3]).ToDictionary(kv => kv.Key, kv => LoadTile(kv.Value));
            int set = 0, cleared = 0;
            for (int r = 4; r < args.Count; r++)
            {
                var row = args[r];
                for (int i = 0; i < row.Length; i++)
                {
                    char c = row[i];
                    var pos = new Vector3Int(origin.x + i, origin.y - (r - 4), 0);
                    if (c == '_' || c == ' ') continue;
                    if (c == '.') { if (tm.HasTile(pos)) cleared++; tm.SetTile(pos, null); continue; }
                    if (!legend.TryGetValue(c, out var tile)) throw new EditException($"'{c}' is not in the legend (row {r - 4}, column {i})");
                    tm.SetTile(pos, tile);
                    set++;
                }
            }
            EditorUtility.SetDirty(tm);
            return $"painted {args.Count - 4} row(s) of {args[1]}: set {set}, cleared {cleared}{RebuildColliders(tm)}";
        }

        /// <summary>
        /// 塗った Tilemap の当たり判定の形を作り直す。画面のエディターなら次のフレームで作り直されるが、
        /// バッチのコマンドはそれを待たずに保存するので、CompositeCollider2D の形が古いまま残る。
        /// 物理の部品が無くても動くよう、型は名前で探す。
        /// </summary>
        static string RebuildColliders(Tilemap tm)
        {
            var done = new List<string>();
            foreach (var c in tm.GetComponents<Component>())
            {
                if (c == null) continue;
                var type = c.GetType();
                string method = type.Name == "TilemapCollider2D" ? "ProcessTilemapChanges" : type.Name == "CompositeCollider2D" ? "GenerateGeometry" : null;
                if (method == null) continue;
                var m = type.GetMethod(method, System.Type.EmptyTypes);
                if (m == null) continue;
                // 塗り直しても変わらないマスしかないと、変更を拾うだけでは古い形が残る。入れ直して全部から作らせる
                if (type.Name == "TilemapCollider2D" && c is Behaviour bh && bh.enabled) { bh.enabled = false; bh.enabled = true; }
                m.Invoke(c, null);
                EditorUtility.SetDirty(c);
                done.Add($"{type.Name}.{method}");
            }
            // Composite は TilemapCollider2D の形から作るので、両方あれば Composite をもう一度
            var composite = tm.GetComponent("CompositeCollider2D");
            if (composite != null) composite.GetType().GetMethod("GenerateGeometry", System.Type.EmptyTypes)?.Invoke(composite, null);
            return done.Count > 0 ? $" (colliders rebuilt: {string.Join(", ", done)})" : "";
        }

        static string TileGet(EditTarget target, List<string> args)
        {
            var tm = TilemapAt(target, args[1]);
            tm.CompressBounds();
            var bounds = tm.cellBounds;
            var reverse = new Dictionary<TileBase, char>();
            if (args.Count > 2)
                foreach (var kv in Legend(args[2])) { var t = LoadTile(kv.Value); if (t != null) reverse[t] = kv.Key; }
            var unknown = new HashSet<string>();
            var sb = new StringBuilder();
            sb.AppendLine($"{args[1]}: {tm.GetUsedTilesCount()} tile type(s), x {bounds.xMin}..{bounds.xMax - 1}, y {bounds.yMin}..{bounds.yMax - 1} (rows from top, left = x {bounds.xMin})");
            for (int y = bounds.yMax - 1; y >= bounds.yMin; y--)
            {
                var line = new StringBuilder();
                for (int x = bounds.xMin; x < bounds.xMax; x++)
                {
                    var t = tm.GetTile(new Vector3Int(x, y, 0));
                    if (t == null) { line.Append('.'); continue; }
                    if (reverse.TryGetValue(t, out var c)) line.Append(c);
                    else { line.Append('?'); unknown.Add(t.name); }
                }
                sb.AppendLine($"{y,4} {line}");
            }
            if (unknown.Count > 0) sb.AppendLine($"? = {string.Join(", ", unknown)}");
            return sb.ToString().TrimEnd();
        }
#endif
    }
}
