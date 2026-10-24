using UnityEngine;

namespace RO
{
    /// Her 10 bölümde bir dünya değişir: 1-10 yeşil çayır, 11-20 çöl, 21-30 mantar diyarı.
    /// Oyuncu ilerledikçe yeni bir yere vardığını hissetsin diye zemin, gökyüzü, tepeler ve süsler birlikte değişir.
    public class Theme
    {
        public string name, terrain, hills, backdrop, ground;
        public Color sky, groundTint;
        public string[] deco;

        static readonly Theme[] All =
        {
            new Theme { name = "Çayır", terrain = "terrain_grass_block", hills = "background_color_hills", backdrop = "background_color_trees",
                ground = "background_solid_grass", groundTint = Art.Hex("#B8F0A8"), sky = Art.Hex("#8ED0FF"),
                deco = new[] { "bush", "bush", "grass", "mushroom_red", "mushroom_brown", "fence", "bush", "grass_purple" } },
            new Theme { name = "Çöl", terrain = "terrain_sand_block", hills = "background_color_desert", backdrop = "background_color_desert",
                ground = "background_solid_sand", groundTint = Art.Hex("#FFF3D6"), sky = Art.Hex("#FFD49A"),
                deco = new[] { "cactus", "cactus", "rock", "sign", "fence_broken", "cactus" } },
            new Theme { name = "Mantar Diyarı", terrain = "terrain_purple_block", hills = "background_color_mushrooms", backdrop = "background_color_mushrooms",
                ground = "background_solid_grass", groundTint = Art.Hex("#D9C2FF"), sky = Art.Hex("#C7B4FF"),
                deco = new[] { "mushroom_red", "mushroom_brown", "grass_purple", "mushroom_red", "bush", "grass_purple" } },
        };

        public static Theme Get(int level) => All[Mathf.Clamp(level / 10, 0, All.Length - 1)];
    }
}
