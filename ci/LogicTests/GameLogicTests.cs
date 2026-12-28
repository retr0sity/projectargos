using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>Every test starts a new game: one of each manager, as in the first scene.</summary>
public class GameLogicTests
{
    HungerManager hunger;
    MoodManager mood;
    PlayerWallet wallet;
    CartManager cart;
    InventoryManager inventory;
    QuestManager quests;
    FridgeManager fridge;

    static T Create<T>() where T : MonoBehaviour, new()
    {
        foreach (var field in typeof(T).GetFields(BindingFlags.Static | BindingFlags.NonPublic).Where(f => f.FieldType == typeof(T)))
            field.SetValue(null, null);
        return new GameObject().AddComponent<T>();
    }

    [SetUp]
    public void NewGame()
    {
        hunger = Create<HungerManager>();
        mood = Create<MoodManager>();
        wallet = Create<PlayerWallet>();
        cart = Create<CartManager>();
        inventory = Create<InventoryManager>();
        quests = Create<QuestManager>();
        fridge = Create<FridgeManager>();
    }

    static RecipeDefinition Recipe(params (string name, int quantity)[] needs) => new RecipeDefinition
    {
        recipeName = "Cake",
        resultMealName = "Birthday cake",
        requiredIngredients = needs.Select(n => new RecipeDefinition.IngredientRequirement { ingredientName = n.name, quantity = n.quantity }).ToList()
    };

    [Test]
    public void SecondManagerDoesNotReplaceTheFirst()
    {
        new GameObject().AddComponent<PlayerWallet>();
        Assert.That(PlayerWallet.Instance, Is.SameAs(wallet));
    }

    [Test]
    public void HungerStaysBetweenItsLimits()
    {
        hunger.Eat();
        Assert.That(hunger.hunger, Is.EqualTo(100));
        hunger.DecreaseHunger();
        Assert.That(hunger.hunger, Is.EqualTo(80));
        hunger.DecreaseHunger(500);
        Assert.That(hunger.hunger, Is.EqualTo(0));
    }

    [Test]
    public void StarvingCostsMoodOnlyOnce()
    {
        hunger.DecreaseHunger(100);
        hunger.DecreaseHunger();
        Assert.That(mood.mood, Is.EqualTo(40));
        Assert.That(MoodFloatingText.Last, Is.EqualTo("So hungry..."));
    }

    [Test]
    public void MoodStaysBetweenItsLimits()
    {
        for (int i = 0; i < 20; i++) mood.IncreaseMood();
        Assert.That(mood.mood, Is.EqualTo(100));
        for (int i = 0; i < 20; i++) mood.DecreaseMood();
        Assert.That(mood.mood, Is.EqualTo(0));
    }

    [Test]
    public void WalletKnowsWhatItCanAfford()
    {
        Assert.That(wallet.CanAfford(20), Is.True);
        Assert.That(wallet.CanAfford(20.01f), Is.False);
        wallet.Spend(5);
        wallet.AddFunds(1);
        Assert.That(wallet.balance, Is.EqualTo(16));
        wallet.Spend(100);
        Assert.That(wallet.balance, Is.EqualTo(0));
    }

    [Test]
    public void CartTotalFollowsTheItems()
    {
        cart.AddItem(new ProductData("Milk", 1.5f));
        cart.AddItem(new ProductData("Eggs", 2.25f));
        cart.AddItem(new ProductData("Milk", 1.5f) { dailyPrice = 1 });
        Assert.That(cart.Total, Is.EqualTo(4.75f));
        cart.RemoveItem(1);
        cart.RemoveItem(7);
        cart.RemoveItem(-1);
        Assert.That(cart.items, Has.Count.EqualTo(2));
        Assert.That(cart.Total, Is.EqualTo(2.5f).Within(0.001f));
    }

    [Test]
    public void ShoppingEndsUpInTheFridge()
    {
        cart.AddItem(new ProductData("Milk", 1));
        cart.AddItem(new ProductData("Milk", 1));
        cart.AddItem(new ProductData("Eggs", 2));
        inventory.AddFromCart();
        Assert.That(cart.items, Is.Empty);
        Assert.That(cart.Total, Is.EqualTo(0));

        inventory.AddCookedMeal("Soup", "Soup", MealQualityTier.Tasty);
        Assert.That(fridge.StoreAllIngredientsFromInventory(inventory), Is.EqualTo(3));
        Assert.That(inventory.items.Single().mealName, Is.EqualTo("Soup"));
        Assert.That(fridge.BuildContentsSummary().Replace("\r", ""), Is.EqualTo("Fridge Contents:\n- Milk x2\n- Eggs x1"));
    }

    [Test]
    public void CookingUsesTheIngredients()
    {
        var cake = Recipe(("Milk", 2), ("Eggs", 1));
        inventory.AddIngredient("Milk");
        fridge.StoreAllIngredientsFromInventory(inventory);
        Assert.That(fridge.TryStartRecipe(cake), Is.False);
        Assert.That(fridge.GetMissingIngredients(cake), Is.EqualTo(new[] { "Milk x1", "Eggs x1" }));
        Assert.That(fridge.StoredIngredients.Single().quantity, Is.EqualTo(1), "a failed attempt must cost nothing");

        inventory.AddIngredient("Milk");
        inventory.AddIngredient("Eggs");
        fridge.StoreAllIngredientsFromInventory(inventory);
        Assert.That(fridge.TryStartRecipe(cake), Is.True);
        Assert.That(fridge.StoredIngredients, Is.Empty);
        Assert.That(fridge.PendingMeal.resultMealName, Is.EqualTo("Birthday cake"));
        Assert.That(fridge.TryStartRecipe(Recipe()), Is.False, "one meal at a time");
    }

    [TestCase(MealQualityTier.Simple, 65)]
    [TestCase(MealQualityTier.Tasty, 70)]
    [TestCase(MealQualityTier.Excellent, 75)]
    public void EatingHelpsHungerMoodAndTheQuest(MealQualityTier quality, float expectedMood)
    {
        hunger.DecreaseHunger(50);
        quests.StartQuest2();
        inventory.AddCookedMeal("Soup", "Soup", quality);
        inventory.EatMeal(inventory.items[0]);
        Assert.That(hunger.hunger, Is.EqualTo(70));
        Assert.That(mood.mood, Is.EqualTo(expectedMood));
        Assert.That(quests.IsQuest2Complete(), Is.True);
        Assert.That(inventory.items, Is.Empty);
    }

    [Test]
    public void EmptyCartCostsNothing()
    {
        foreach (float price in new[] { 0.1f, 0.2f, 0.7f }) cart.AddItem(new ProductData("Milk", price));
        while (cart.items.Count > 0) cart.RemoveItem(0);
        Assert.That(cart.Total, Is.EqualTo(0));
    }

    [Test]
    public void ResettingGivesTheStartingValuesBack()
    {
        wallet.Spend(15);
        mood.DecreaseMood();
        inventory.AddIngredient("Milk");
        fridge.StoreAllIngredientsFromInventory(inventory);
        fridge.TryStartRecipe(Recipe(("Milk", 1)));
        inventory.AddIngredient("Eggs");
        fridge.StoreAllIngredientsFromInventory(inventory);
        inventory.AddIngredient("Eggs");

        wallet.ResetWallet();
        mood.ResetMood();
        inventory.ResetInventory();
        FridgeManager.ResetFridge();

        Assert.That(wallet.balance, Is.EqualTo(20));
        Assert.That(mood.mood, Is.EqualTo(50));
        Assert.That(inventory.items, Is.Empty);
        Assert.That(fridge.StoredIngredients, Is.Empty);
        Assert.That(fridge.HasPendingMeal(), Is.False);
    }

    [Test]
    public void IngredientsCannotBeEaten()
    {
        inventory.AddIngredient("Eggs");
        inventory.EatMeal(inventory.items[0]);
        inventory.EatMeal(null);
        Assert.That(inventory.items, Has.Count.EqualTo(1));
        Assert.That(mood.mood, Is.EqualTo(50));
    }

    [Test]
    public void QuestGoesThroughItsStages()
    {
        quests.AdvanceQuest1();
        Assert.That(quests.quest1.IsStarted(), Is.False, "cannot advance before it starts");
        quests.StartQuest1();
        quests.StartQuest1();
        Assert.That(quests.quest1.GetDescription(), Does.StartWith("Find a recipe"));
        quests.AdvanceQuest1();
        Assert.That(quests.quest1.GetDescription(), Does.StartWith("Cook the birthday cake"));
        quests.AdvanceQuest1();
        quests.AdvanceQuest1();
        Assert.That(quests.IsQuest1Complete(), Is.True);
        Assert.That(quests.quest1.GetDescription(), Is.EqualTo("Quest Complete!"));
        quests.ResetQuest();
        Assert.That(quests.quest1.IsStarted(), Is.False);
    }
}
