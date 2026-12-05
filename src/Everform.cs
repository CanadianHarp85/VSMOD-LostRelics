using System;
using System.Collections.Generic;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace LostRelics
{
    /// <summary>
    /// Scroll of Everform: shapeless grid recipe "scroll + any vanilla item with durability"
    /// gives the item back with +100,000 durability (max and current).
    /// </summary>
    public static class Everform
    {
        public const int Bonus = 100000;
        public const string CountAttr = "lostrelicsEverform";

        public static void RegisterRecipes(ICoreServerAPI sapi)
        {
            var world = sapi.World;
            var scroll = world.GetItem(new AssetLocation(LostRelicsMod.Domain, "scroll-everform"));
            if (scroll == null) { sapi.Logger.Warning("[lostrelics] scroll-everform not found, no Everform recipes."); return; }

            int n = 0;
            foreach (var item in world.Items)
            {
                if (item?.Code == null || item.IsMissing || item.Code.Domain != "game" || item.Durability <= 0) continue;
                var recipe = new GridRecipe
                {
                    Name = new AssetLocation(LostRelicsMod.Domain, "everform-" + item.Code.Path),
                    IngredientPattern = "ST",
                    Width = 2,
                    Height = 1,
                    Shapeless = true,
                    CopyAttributesFrom = "T",
                    AverageDurability = false,
                    ShowInCreatedBy = false,
                    Ingredients = new Dictionary<string, CraftingRecipeIngredient>
                    {
                        { "S", new CraftingRecipeIngredient { Type = EnumItemClass.Item, Code = scroll.Code.Clone(), Quantity = 1 } },
                        { "T", new CraftingRecipeIngredient { Type = EnumItemClass.Item, Code = item.Code.Clone(), Quantity = 1 } },
                    },
                    Output = new CraftingRecipeIngredient { Type = EnumItemClass.Item, Code = item.Code.Clone(), Quantity = 1 }
                };
                recipe.OnParsed(world);
                if (recipe.Resolve(world, "Lost Relics everform"))
                {
                    sapi.RegisterCraftingRecipe(recipe);
                    n++;
                }
            }
            sapi.Logger.Notification("[lostrelics] Registered {0} Scroll of Everform recipes.", n);
        }

        public static bool IsEverformRecipe(IRecipeBase recipe)
        {
            var name = (recipe as RecipeBase)?.Name;
            return name != null && name.Domain == LostRelicsMod.Domain && name.Path.StartsWith("everform-");
        }

        /// <summary>Called after the vanilla output stack was generated.</summary>
        public static void ApplyToOutput(ItemSlot[] inputSlots, ItemSlot outputSlot)
        {
            var output = outputSlot?.Itemstack;
            if (output == null) return;
            ItemStack tool = null;
            foreach (var s in inputSlots)
            {
                var st = s?.Itemstack;
                if (st == null || st.Collectible.Code.Domain == LostRelicsMod.Domain) continue;
                tool = st;
                break;
            }
            if (tool == null) return;
            int remaining = tool.Collectible.GetRemainingDurability(tool);
            int count = tool.Attributes.GetInt(CountAttr, 0) + 1;
            output.Attributes.SetInt(CountAttr, count);
            output.Attributes.SetInt("durability", remaining + Bonus);
        }
    }
}
