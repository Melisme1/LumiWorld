using System;

namespace LumiWorld.Acs
{
    // Main-thread transfer commands; UI never mutates two inventories independently.
    public static class CreatureFoodTransferService
    {
        public static bool Deposit(ResourceInventory warehouse, CreatureFoodStore pantries,
            CreatureFoodRules foods, string habitatId, string individualId, string foodId, int amount, out string reason)
        {
            if (warehouse == null || pantries == null || foods == null ||
                !pantries.IsResident(habitatId, individualId))
            { reason = "This creature has left the biome, or the warehouse is unavailable."; return false; }
            if (amount <= 0 || !foods.ContainsFood(foodId))
            { reason = "Choose a food and an amount above 0."; return false; }
            bool done = warehouse.TryConsume(foodId, amount, () => pantries.TryAdd(individualId, foodId, amount));
            reason = done ? "Food added to this creature's stock." : "Not enough food in the warehouse.";
            return done;
        }
        public static int Withdraw(ResourceInventory warehouse, CreatureFoodStore pantries,
            ResourceData resource, string individualId, int requested, out string reason)
        {
            if (warehouse == null || pantries == null || resource == null || requested <= 0)
            { reason = "Warehouse unavailable or invalid amount."; return 0; }
            int amount = (int)Math.Min(requested, Math.Min(pantries.GetAmount(individualId, resource.resourceID), warehouse.GetFreeSpace(resource)));
            if (amount <= 0) { reason = "Its food stock is empty, or the warehouse is full."; return 0; }
            bool done = warehouse.TryAddAll(new[] { new ResourceInventory.Deposit(resource, amount) }, () =>
            {
                if (!pantries.TryTake(individualId, resource.resourceID, amount))
                    throw new InvalidOperationException("Creature food stock changed during withdrawal.");
            });
            reason = done ? "Returned " + amount + " to the warehouse." : "Could not move the food.";
            return done ? amount : 0;
        }
    }
}
