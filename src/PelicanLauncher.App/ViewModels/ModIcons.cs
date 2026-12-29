using Avalonia;
using Avalonia.Media;

namespace PelicanLauncher.App.ViewModels;

// Small palette sprites rendered on an integer grid.
internal static class ModIcons
{
    private static readonly Dictionary<char, IBrush> Colors = new()
    {
        ['#'] = Brush.Parse("#572D25"), ['w'] = Brush.Parse("#FFF9DA"), ['r'] = Brush.Parse("#EC4239"),
        ['o'] = Brush.Parse("#F99724"), ['y'] = Brush.Parse("#FFD94C"), ['b'] = Brush.Parse("#97502B"),
        ['g'] = Brush.Parse("#58A834"), ['l'] = Brush.Parse("#ACDD3B"), ['p'] = Brush.Parse("#AE66CE"),
        ['s'] = Brush.Parse("#FF9A97"), ['v'] = Brush.Parse("#723D9C")
    };

    private static readonly IImage Heart = Sprite(
        "..###..###..", ".#rrr##rrr#.", "#rwwrrrrrrr#", "#rwrrrrrrrr#", "#rrrrrrrrrb#",
        ".#rrrrrrrb#.", "..#rrrrrb#..", "...#rrrb#...", "....#rb#....", ".....##.....");
    private static readonly IImage Chest = Sprite(
        "..########..", ".#yooooooy#.", "#oybbbbbbyo#", "#oybbbbbbyo#", "############",
        "#oybb##bbyo#", "#oyb#yy#byo#", "#bybb##bbyb#", "#bbbbbbbbbb#", ".##########.");
    private static readonly IImage Star = Sprite(
        ".....##.....", "....#pp#....", "....#wp#....", "####wwpp####", "#ppwppppppv#",
        ".#pppppppv#.", "..#pppppv#..", "..#pppppv#..", ".#ppv##ppv#.", ".#v##..##v#.", ".##......##.");
    private static readonly IImage Leaf = Sprite(
        ".......####.", "......#lllg#", ".....#llggg#", ".###.#lggg#.", "#llg##gg##..",
        "#llgg#g#....", ".##gg#g#....", "...###g#....", ".....#g#....", "...##bbb##..", "..#########.");
    private static readonly IImage Flower = Sprite(
        "....###.....", ".###sws###..", "#ssrsssrss#.", "#wsryyyssr#.", ".#ssyoyss#..",
        ".#rssyssr#..", "..###r###...", "....#g#.###.", ".####g#llg#.", ".#lg#ggg##..", "..###g##....");
    private static readonly IImage Rabbit = Sprite(
        "..##....##..", ".#ww#..#ww#.", ".#ws#..#sw#.", ".#ws####sw#.", "..#wwwwww#..",
        ".#wwwwwwww#.", "#ww#wwww#ww#", "#ww#wwww#ww#", "#wswwsswwsw#", ".#wwwwwwww#.", "..########..");

    public static IImage For(string id) => id.ToLowerInvariant() switch
    {
        "pathoschild.contentpatcher" => Chest,
        "spacechase0.spacecore" => Star,
        "nature.natureinthevalley" => Leaf,
        "nature.natureinvalleycontent" => Flower,
        "smolhooman.wildanimalsinthevalley" => Rabbit,
        _ => Heart
    };

    private static IImage Sprite(params string[] rows)
    {
        var group = new DrawingGroup();
        using (var context = group.Open())
        {
            for (var y = 0; y < rows.Length; y++)
                for (var x = 0; x < rows[y].Length; x++)
                    if (Colors.TryGetValue(rows[y][x], out var brush))
                        context.FillRectangle(brush, new Rect(x * 2, y * 2, 2, 2));
        }
        return new DrawingImage(group);
    }
}
