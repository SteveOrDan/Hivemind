using Console.Database;

namespace Console
{
    public static class PlayerCheats
    {
        [ConsoleCommand("/god", "Toggles god mode.", permission: CommandPermission.Cheat)]
        public static void GodMode()
        {
            // Player.IsInvincible = !Player.IsInvincible;
        }

        [ConsoleCommand("/teleport", "Teleports the player.", "<x> <y> <z>")]
        public static void Teleport(float x, float y, float z)
        {
            // Player.Position = new Vector3(x, y, z);
        }

        [ConsoleCommand("/give", "Gives an item to the player.", "<item> [amount]")]
        public static string GiveItem(string itemId, int amount = 1)
        {
            // Inventory.Add(itemId, amount);
            return $"Gave {amount}x {itemId}."; // returned strings auto-appear in console
        }
    }
}