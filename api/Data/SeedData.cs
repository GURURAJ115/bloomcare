using System.Text.Json;
using LeanPcos.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeanPcos.Api.Data;

public static class SeedData
{
    public static async Task InitializeAsync(AppDbContext db, bool seedDemoUsers = false)
    {
        await db.Database.EnsureCreatedAsync();
        await Services.SchemaUpgradeService.EnsurePhase4SchemaAsync(db);

        // Auto-upgrade any legacy deprecated gemini-2.5-flash configs on deploy
        var legacyAi = await db.UserAiConfigs
            .Where(a => a.ModelName == "gemini-2.5-flash")
            .ToListAsync();
        if (legacyAi.Count > 0)
        {
            foreach (var cfg in legacyAi) cfg.ModelName = "gemini-3.5-flash-lite";
            await db.SaveChangesAsync();
        }

        // Seed shared static catalogs in ALL environments if empty
        if (!await db.FoodCatalog.AnyAsync())
        {
            db.FoodCatalog.AddRange(
                new FoodCatalogItem { Name = "Boiled Egg (1)", Keywords = "egg,boiled,anda", Category = "protein", ServingLabel = "1 egg", ProteinG = 6.0, FiberG = 0.0, HealthyFat = true, FissureFriendly = true, MicroTags = "B12,Choline,Iron" },
                new FoodCatalogItem { Name = "Office Chicken Serving", Keywords = "chicken,gravy,curry,grilled", Category = "protein", ServingLabel = "1 serving", ProteinG = 22.0, FiberG = 0.5, HealthyFat = false, FissureFriendly = true, MicroTags = "High Protein,Iron" },
                new FoodCatalogItem { Name = "Fish Curry / Piece", Keywords = "fish,salmon,omega", Category = "protein", ServingLabel = "1 piece", ProteinG = 18.0, FiberG = 0.0, HealthyFat = true, FissureFriendly = true, MicroTags = "Omega-3,Vitamin D" },
                new FoodCatalogItem { Name = "Paneer Serving", Keywords = "paneer,cottage cheese", Category = "protein", ServingLabel = "1 small bowl", ProteinG = 10.0, FiberG = 0.2, HealthyFat = true, FissureFriendly = true, MicroTags = "Calcium,Protein" },
                new FoodCatalogItem { Name = "Thick Sambar (1 bowl)", Keywords = "sambar,dal,lentil", Category = "meal", ServingLabel = "1 bowl", ProteinG = 4.5, FiberG = 3.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Soluble Fiber,Plant Protein" },
                new FoodCatalogItem { Name = "Palya / Veg Stir-Fry", Keywords = "palya,sabzi,veg,poriyal", Category = "meal", ServingLabel = "1 bowl", ProteinG = 2.0, FiberG = 3.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Fiber,Vitamins" },
                new FoodCatalogItem { Name = "Vegetable Salad", Keywords = "salad,cucumber,carrot,greens", Category = "meal", ServingLabel = "1 bowl", ProteinG = 1.0, FiberG = 3.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Pre-Meal Fiber" },
                new FoodCatalogItem { Name = "Idli (2 pcs)", Keywords = "idli,idly", Category = "breakfast", ServingLabel = "2 idlis", ProteinG = 4.0, FiberG = 1.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Fermented,Gentle Gut" },
                new FoodCatalogItem { Name = "Dosa (1)", Keywords = "dosa,dose", Category = "breakfast", ServingLabel = "1 dosa", ProteinG = 3.5, FiberG = 1.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Fermented" },
                new FoodCatalogItem { Name = "Upma (1 bowl)", Keywords = "upma,uppittu,rava", Category = "breakfast", ServingLabel = "1 bowl", ProteinG = 3.5, FiberG = 2.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Warm Comfort" },
                new FoodCatalogItem { Name = "Whole Wheat Chapati (1)", Keywords = "chapati,roti,phulka", Category = "meal", ServingLabel = "1 chapati", ProteinG = 3.0, FiberG = 2.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Whole Grain Fiber" },
                new FoodCatalogItem { Name = "Rice (Small Portion)", Keywords = "rice,anna,steamed", Category = "meal", ServingLabel = "1 small cup", ProteinG = 2.5, FiberG = 0.6, HealthyFat = false, FissureFriendly = true, MicroTags = "Quick Energy" },
                new FoodCatalogItem { Name = "Curd / Yogurt (1 bowl)", Keywords = "curd,yogurt,dahi", Category = "protein", ServingLabel = "1 bowl", ProteinG = 4.0, FiberG = 0.0, HealthyFat = true, FissureFriendly = true, MicroTags = "Probiotics,Calcium" },
                new FoodCatalogItem { Name = "Seed-Cycling Laddoo (1)", Keywords = "seed laddoo,laddoo,homemade,ghee,dates", Category = "seed", ServingLabel = "1 laddoo", ProteinG = 3.5, FiberG = 2.2, HealthyFat = true, FissureFriendly = true, MicroTags = "Healthy Fats,Zinc,Magnesium" },
                new FoodCatalogItem { Name = "Flaxseed Powder (1 tsp)", Keywords = "flax,flaxseed,alsi", Category = "seed", ServingLabel = "1 tsp", ProteinG = 1.5, FiberG = 2.5, HealthyFat = true, FissureFriendly = true, MicroTags = "Omega-3,Soluble Fiber" },
                new FoodCatalogItem { Name = "Roasted Pumpkin & Sunflower Seeds", Keywords = "pumpkin,sunflower,seeds", Category = "seed", ServingLabel = "1 tbsp", ProteinG = 3.0, FiberG = 1.5, HealthyFat = true, FissureFriendly = true, MicroTags = "Magnesium,Vitamin E,Zinc" },
                new FoodCatalogItem { Name = "Soaked Badam (4–5)", Keywords = "badam,almond,soaked", Category = "seed", ServingLabel = "4–5 almonds", ProteinG = 1.5, FiberG = 1.0, HealthyFat = true, FissureFriendly = true, MicroTags = "Vitamin E,Healthy Fat" },
                new FoodCatalogItem { Name = "Papaya (1 bowl)", Keywords = "papaya,pappali", Category = "fruit", ServingLabel = "1 bowl", ProteinG = 0.7, FiberG = 3.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Best for Fissure Comfort" },
                new FoodCatalogItem { Name = "Guava (1)", Keywords = "guava,peru,amrood", Category = "fruit", ServingLabel = "1 medium", ProteinG = 2.0, FiberG = 5.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Top Fiber,Vitamin C" },
                new FoodCatalogItem { Name = "Pomegranate (1 bowl)", Keywords = "pomegranate,anar,dalimb", Category = "fruit", ServingLabel = "1 small bowl", ProteinG = 1.5, FiberG = 3.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Antioxidants,Iron Support" },
                new FoodCatalogItem { Name = "Apple (1)", Keywords = "apple,seb", Category = "fruit", ServingLabel = "1 medium", ProteinG = 0.5, FiberG = 4.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Soluble Fiber (Pectin)" },
                new FoodCatalogItem { Name = "Ripe Banana (1)", Keywords = "banana,ripe,kela", Category = "fruit", ServingLabel = "1 ripe", ProteinG = 1.3, FiberG = 3.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Potassium,Energy (only ripe!)" },
                new FoodCatalogItem { Name = "Watermelon (1 bowl)", Keywords = "watermelon,tarbuj", Category = "fruit", ServingLabel = "1 bowl", ProteinG = 0.9, FiberG = 0.6, HealthyFat = false, FissureFriendly = true, MicroTags = "Hydrating" },
                new FoodCatalogItem { Name = "Eat Better Co Hazelnut Laddoo (1)", Keywords = "hazelnut,eat better,chocolate laddoo", Category = "craving", ServingLabel = "10g laddoo", ProteinG = 1.2, FiberG = 0.8, HealthyFat = true, FissureFriendly = true, MicroTags = "No Added Sugar Sweet" },
                new FoodCatalogItem { Name = "Healthy Master Multigrain Chips (½ pack)", Keywords = "chips,multigrain,healthy master,ragi,jowar,soya,quinoa,pudina", Category = "craving", ServingLabel = "½ pack", ProteinG = 2.5, FiberG = 2.0, HealthyFat = false, FissureFriendly = false, MicroTags = "Pair with water!" },
                new FoodCatalogItem { Name = "Panipuri (5–6 puris)", Keywords = "panipuri,pani puri,golgappa", Category = "craving", ServingLabel = "5–6 puris", ProteinG = 3.0, FiberG = 2.0, HealthyFat = false, FissureFriendly = false, MicroTags = "Chana/Mint Water Boost" },
                new FoodCatalogItem { Name = "Masalapuri (1 plate)", Keywords = "masalapuri,masala puri,chaat", Category = "craving", ServingLabel = "1 plate", ProteinG = 4.5, FiberG = 3.5, HealthyFat = false, FissureFriendly = false, MicroTags = "Peas/Chana Fiber + Water" },
                new FoodCatalogItem { Name = "Roasted Makhana Chaat", Keywords = "makhana,foxnut,chaat", Category = "snack", ServingLabel = "1 bowl", ProteinG = 2.5, FiberG = 2.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Light Crunch" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.WorkoutTemplates.AnyAsync())
        {
            string J(params object[] items) => JsonSerializer.Serialize(items);
            db.WorkoutTemplates.AddRange(
                new WorkoutTemplate { DayOfWeekNumber = 0, IsPeriodMode = true, IsRestDay = false, DurationMinutes = 12, Title = "Period Mode — Cozy Gentle Flow", Subtitle = "Zero pressure · Rest shield ON", ExercisesJson = J(new { name = "Seated Cat-Cow Stretch", reps = "1 min", note = "Gentle spine & belly relaxation" }, new { name = "Butterfly Pose", reps = "2 min", note = "Slow deep exhales" }, new { name = "Supine Knee-to-Chest Hug", reps = "1 min/side", note = "Soothes tummy pinch/gas" }, new { name = "Legs Up the Wall", reps = "5–8 min", note = "Pure cortisol calm" }) },
                new WorkoutTemplate { DayOfWeekNumber = 1, Title = "Lower Body Slow Strength", Subtitle = "PG-friendly · 6:30 PM", DurationMinutes = 22, ExercisesJson = J(new { name = "Bodyweight Squats", reps = "3 × 12", note = "Slow & controlled" }, new { name = "Glute Bridges", reps = "3 × 15", note = "Pause 2s at the top" }, new { name = "Reverse Lunges", reps = "3 × 10 / leg", note = "Hold wall/bed if needed" }, new { name = "Calf Raises", reps = "3 × 15", note = "Steady breathing" }) },
                new WorkoutTemplate { DayOfWeekNumber = 2, IsRestDay = true, Title = "Active Rest Day", Subtitle = "Tech park walk covers today!", DurationMinutes = 0, ExercisesJson = J(new { name = "Normal Tech Park Walks", reps = "4,000–5,000 steps", note = "Already covered on campus!" }, new { name = "Optional Neck & Shoulder Roll", reps = "2 min", note = "After closing laptop" }) },
                new WorkoutTemplate { DayOfWeekNumber = 3, Title = "Upper Body & Core", Subtitle = "PG-friendly · 6:30 PM", DurationMinutes = 22, ExercisesJson = J(new { name = "Incline Push-ups (Bed/Desk)", reps = "3 × 8–10", note = "Keep core softly braced" }, new { name = "Superman Holds", reps = "3 × 20s", note = "Back posture after desk work" }, new { name = "Plank", reps = "3 × 20–30s", note = "Knees down is 100% great!" }, new { name = "Bird-Dog", reps = "3 × 10 / side", note = "Slow opposite arm & leg" }) },
                new WorkoutTemplate { DayOfWeekNumber = 4, Title = "Hormone-Calming Yoga", Subtitle = "Evening unwind · 6:30 PM", DurationMinutes = 25, ExercisesJson = J(new { name = "Slow Surya Namaskar", reps = "4–6 rounds", note = "Easy nasal breathing" }, new { name = "Butterfly Pose", reps = "2 min", note = "Gentle pelvic circulation" }, new { name = "Garland Pose (Malasana)", reps = "1 min", note = "Great for fissure comfort too" }, new { name = "Legs Up the Wall", reps = "5 min", note = "Lower evening cortisol" }) },
                new WorkoutTemplate { DayOfWeekNumber = 5, Title = "Full-Body Slow Strength", Subtitle = "PG-friendly · 6:30 PM", DurationMinutes = 24, ExercisesJson = J(new { name = "Sumo Squats", reps = "3 × 12", note = "Wide stance, toes slightly out" }, new { name = "Wall Sit", reps = "3 × 30s", note = "Find a quiet PG wall" }, new { name = "Glute Bridge March", reps = "3 × 12", note = "Alternate lifting gently" }, new { name = "Dead Bug", reps = "3 × 10 / side", note = "Slow lower back hug" }) },
                new WorkoutTemplate { DayOfWeekNumber = 6, IsRestDay = true, Title = "Cozy Rest & Easy Walk", Subtitle = "Enjoy your weekend", DurationMinutes = 0, ExercisesJson = J(new { name = "Light Stroll or Rest", reps = "As you feel", note = "Zero guilt rest day" }, new { name = "Warm Water & Ripe Fruit", reps = "Anytime", note = "Keep hydration gentle" }) },
                new WorkoutTemplate { DayOfWeekNumber = 7, IsRestDay = true, Title = "Sunday Reset & Rest", Subtitle = "Recharge for the week", DurationMinutes = 0, ExercisesJson = J(new { name = "Rest & Prep Seed Box", reps = "5 min", note = "Top up seeds & badam cup" }, new { name = "Legs Up the Wall (Optional)", reps = "5 min", note = "Calm Sunday evening" }) }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.CravingCards.AnyAsync())
        {
            db.CravingCards.AddRange(
                new CravingCard { Title = "Panipuri", Category = "Street Food", ZeroGuiltTip = "Ask for more chana/sprouts, less potato, and spicy mint water. Enjoy 5–6 puris guilt-free!", SmartPairing = "Pair with a glass of plain water afterward.", BestTime = "5:00–6:00 PM", Accent = "sage" },
                new CravingCard { Title = "Masalapuri", Category = "Street Food", ZeroGuiltTip = "Keep it light on sev and sweet chutney — peas/chana base actually gives fiber & protein!", SmartPairing = "Best enjoyed around 5–6 PM, followed by water.", BestTime = "5:00–6:00 PM", Accent = "terracotta" },
                new CravingCard { Title = "PG Chaat Swap", Category = "PG Easy", ZeroGuiltTip = "Roasted makhana + chopped onion + tomato + squeeze of lemon + chaat masala.", SmartPairing = "Crunchy, cozy, and super quick in your PG room.", BestTime = "Evening", Accent = "amber" },
                new CravingCard { Title = "Sweet Craving", Category = "Sweet", ZeroGuiltTip = "1–2 Eat Better Co Hazelnut Laddoos (10g each), 1 homemade seed laddoo, OR 1–2 squares of 70% dark chocolate.", SmartPairing = "You do NOT need to skip sweets when colleagues bring them — enjoy mindfully!", BestTime = "Post-lunch / 5 PM", Accent = "blush" },
                new CravingCard { Title = "Crunch Swap", Category = "Crunch", ZeroGuiltTip = "½ pack of Healthy Master Soya / Ragi / Jowar / Quinoa / Pudina chips.", SmartPairing = "Pair with a few almonds or roasted seeds + extra water (dry snacks love water!).", BestTime = "5:00 PM", Accent = "sage" }
            );
            await db.SaveChangesAsync();
        }

        if (seedDemoUsers && !await db.Users.AnyAsync())
        {
            var her = new AppUser
            {
                Email = "her@bloomcare.local",
                DisplayName = "Bloom",
                Role = AppRoles.User,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Bloom@2026")
            };
            db.Users.Add(her);
            await db.SaveChangesAsync();

            var partner = new AppUser
            {
                Email = "partner@bloomcare.local",
                DisplayName = "Care Partner",
                Role = AppRoles.CareAdmin,
                LinkedOwnerUserId = her.Id,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Care@2026")
            };
            db.Users.Add(partner);

            db.UserProfiles.Add(new UserProfile
            {
                UserId = her.Id,
                Age = 24,
                HeightCm = 162,
                MaintenanceMinKg = 50,
                MaintenanceMaxKg = 52,
                WaterTargetMl = 2500,
                StepTarget = 4500,
                ProteinTargetG = 55,
                FiberTargetG = 25,
                LivingContext = "PG Accommodation + Tech Park Office",
                GoalSummary = "Maintain 50–52 kg gently, steady blood sugar & cortisol, light lean strength, and fissure comfort.",
                ShareActivityWithPartner = true
            });

            db.GamificationStates.Add(new GamificationState
            {
                OwnerUserId = her.Id,
                TotalXp = 140,
                CurrentStreak = 4,
                LongestStreak = 7,
                ShieldsRemaining = 3,
                LastStreakDate = DateOnly.FromDateTime(DateTime.Now).AddDays(-1)
            });

            db.UserAiConfigs.Add(new UserAiConfig
            {
                OwnerUserId = her.Id,
                Provider = "gemini",
                ModelName = "gemini-3.5-flash-lite",
                IsEnabled = false,
                DailyCallLimit = 25,
                CallsToday = 0
            });

            await db.SaveChangesAsync();

            // 8-slot Daily Routine Timetable
            var slots = new[]
            {
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 1, TimeLabel = "08:00", DisplayTime = "8:00 AM",
                    Title = "Wake, Water & Soaked Badam",
                    Description = "1–2 glasses of water + 4–5 soaked badam.",
                    Category = "hydration", IntervalTag = "morning", XpReward = 15, IconName = "droplets",
                    TipText = "Starting with warm or room-temp water keeps digestion gentle and fissure-friendly."
                },
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 2, TimeLabel = "08:15", DisplayTime = "8:15 AM",
                    Title = "PG Egg Boiler Prep",
                    Description = "Boil 1–2 eggs on Tue, Thu, Sat, Sun (or non-egg office days).",
                    Category = "prep", IntervalTag = "morning", XpReward = 10, IconName = "egg",
                    TipText = "Office serves eggs Mon & Fri — boiling 1–2 at PG keeps protein steady every other day!"
                },
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 3, TimeLabel = "09:00", DisplayTime = "9:00 AM",
                    Title = "Steady Breakfast",
                    Description = "Idli / dosa / upma + boiled eggs OR 1 tsp flaxseed powder in sambar/curd.",
                    Category = "meal", IntervalTag = "morning", XpReward = 20, IconName = "utensils",
                    TipText = "Pairing breakfast carbs with eggs or flaxseed smooths morning energy & mood."
                },
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 4, TimeLabel = "11:30", DisplayTime = "11:30 AM",
                    Title = "Mid-Morning Desk Snack",
                    Description = "1 homemade seed laddoo OR 1 bowl fruit (guava, apple, papaya, pomegranate, watermelon).",
                    Category = "snack", IntervalTag = "morning", XpReward = 15, IconName = "apple",
                    TipText = "A quick snack before lunch prevents stress dips and skipped-meal headaches."
                },
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 5, TimeLabel = "13:30", DisplayTime = "1:30 PM",
                    Title = "Office Lunch — Protein First",
                    Description = "1–2 chapati, salad, sambar, palya + eggs (Mon/Fri) or chicken (Wed).",
                    Category = "meal", IntervalTag = "afternoon", XpReward = 25, IconName = "salad",
                    TipText = "Salad & Protein First: eat salad → eggs/chicken/sambar → chapati/rice."
                },
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 6, TimeLabel = "17:00", DisplayTime = "5:00 PM",
                    Title = "Anti-Stress Desk Snack",
                    Description = "1 tbsp roasted pumpkin & sunflower seeds + 1 fruit + water (optional 1–2 hazelnut laddoos or ½ pack multigrain chips).",
                    Category = "snack", IntervalTag = "evening", XpReward = 20, IconName = "sparkles",
                    TipText = "Take a 2-minute pause away from your screen — you deserve calm evenings!"
                },
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 7, TimeLabel = "20:30", DisplayTime = "8:30 PM",
                    Title = "Light, Warm PG Dinner",
                    Description = "1–2 whole wheat chapatis + palya + thick sambar (small rice portion if you like).",
                    Category = "meal", IntervalTag = "night", XpReward = 20, IconName = "moon",
                    TipText = "Warm sambar & soft fiber help keep overnight digestion comfortable."
                },
                new RoutineSlotTemplate
                {
                    OwnerUserId = her.Id, SortOrder = 8, TimeLabel = "21:45", DisplayTime = "9:45 PM",
                    Title = "Last Sip & Tomorrow's Badam",
                    Description = "Finish your last glass of water + soak 5 badam in a cup for tomorrow morning.",
                    Category = "evening", IntervalTag = "night", XpReward = 15, IconName = "heart",
                    TipText = "Tiny night ritual done — future-morning you will be so glad!"
                }
            };
            db.RoutineSlots.AddRange(slots);

            // Seed Indian PG & Office Food Catalog
            var catalog = new[]
            {
                new FoodCatalogItem { Name = "Boiled Egg (1)", Keywords = "egg,boiled,anda", Category = "protein", ServingLabel = "1 egg", ProteinG = 6.0, FiberG = 0.0, HealthyFat = true, FissureFriendly = true, MicroTags = "B12,Choline,Iron" },
                new FoodCatalogItem { Name = "Office Chicken Serving", Keywords = "chicken,gravy,curry,grilled", Category = "protein", ServingLabel = "1 serving", ProteinG = 22.0, FiberG = 0.5, HealthyFat = false, FissureFriendly = true, MicroTags = "High Protein,Iron" },
                new FoodCatalogItem { Name = "Fish Curry / Piece", Keywords = "fish,salmon,omega", Category = "protein", ServingLabel = "1 piece", ProteinG = 18.0, FiberG = 0.0, HealthyFat = true, FissureFriendly = true, MicroTags = "Omega-3,Vitamin D" },
                new FoodCatalogItem { Name = "Paneer Serving", Keywords = "paneer,cottage cheese", Category = "protein", ServingLabel = "1 small bowl", ProteinG = 10.0, FiberG = 0.2, HealthyFat = true, FissureFriendly = true, MicroTags = "Calcium,Protein" },
                new FoodCatalogItem { Name = "Thick Sambar (1 bowl)", Keywords = "sambar,dal,lentil", Category = "meal", ServingLabel = "1 bowl", ProteinG = 4.5, FiberG = 3.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Soluble Fiber,Plant Protein" },
                new FoodCatalogItem { Name = "Palya / Veg Stir-Fry", Keywords = "palya,sabzi,veg,poriyal", Category = "meal", ServingLabel = "1 bowl", ProteinG = 2.0, FiberG = 3.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Fiber,Vitamins" },
                new FoodCatalogItem { Name = "Vegetable Salad", Keywords = "salad,cucumber,carrot,greens", Category = "meal", ServingLabel = "1 bowl", ProteinG = 1.0, FiberG = 3.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Pre-Meal Fiber" },
                new FoodCatalogItem { Name = "Idli (2 pcs)", Keywords = "idli,idly", Category = "breakfast", ServingLabel = "2 idlis", ProteinG = 4.0, FiberG = 1.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Fermented,Gentle Gut" },
                new FoodCatalogItem { Name = "Dosa (1)", Keywords = "dosa,dose", Category = "breakfast", ServingLabel = "1 dosa", ProteinG = 3.5, FiberG = 1.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Fermented" },
                new FoodCatalogItem { Name = "Upma (1 bowl)", Keywords = "upma,uppittu,rava", Category = "breakfast", ServingLabel = "1 bowl", ProteinG = 3.5, FiberG = 2.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Warm Comfort" },
                new FoodCatalogItem { Name = "Whole Wheat Chapati (1)", Keywords = "chapati,roti,phulka", Category = "meal", ServingLabel = "1 chapati", ProteinG = 3.0, FiberG = 2.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Whole Grain Fiber" },
                new FoodCatalogItem { Name = "Rice (Small Portion)", Keywords = "rice,anna,steamed", Category = "meal", ServingLabel = "1 small cup", ProteinG = 2.5, FiberG = 0.6, HealthyFat = false, FissureFriendly = true, MicroTags = "Quick Energy" },
                new FoodCatalogItem { Name = "Curd / Yogurt (1 bowl)", Keywords = "curd,yogurt,dahi", Category = "protein", ServingLabel = "1 bowl", ProteinG = 4.0, FiberG = 0.0, HealthyFat = true, FissureFriendly = true, MicroTags = "Probiotics,Calcium" },
                new FoodCatalogItem { Name = "Seed-Cycling Laddoo (1)", Keywords = "seed laddoo,laddoo,homemade,ghee,dates", Category = "seed", ServingLabel = "1 laddoo", ProteinG = 3.5, FiberG = 2.2, HealthyFat = true, FissureFriendly = true, MicroTags = "Healthy Fats,Zinc,Magnesium" },
                new FoodCatalogItem { Name = "Flaxseed Powder (1 tsp)", Keywords = "flax,flaxseed,alsi", Category = "seed", ServingLabel = "1 tsp", ProteinG = 1.5, FiberG = 2.5, HealthyFat = true, FissureFriendly = true, MicroTags = "Omega-3,Soluble Fiber" },
                new FoodCatalogItem { Name = "Roasted Pumpkin & Sunflower Seeds", Keywords = "pumpkin,sunflower,seeds", Category = "seed", ServingLabel = "1 tbsp", ProteinG = 3.0, FiberG = 1.5, HealthyFat = true, FissureFriendly = true, MicroTags = "Magnesium,Vitamin E,Zinc" },
                new FoodCatalogItem { Name = "Soaked Badam (4–5)", Keywords = "badam,almond,soaked", Category = "seed", ServingLabel = "4–5 almonds", ProteinG = 1.5, FiberG = 1.0, HealthyFat = true, FissureFriendly = true, MicroTags = "Vitamin E,Healthy Fat" },
                new FoodCatalogItem { Name = "Papaya (1 bowl)", Keywords = "papaya,pappali", Category = "fruit", ServingLabel = "1 bowl", ProteinG = 0.7, FiberG = 3.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Best for Fissure Comfort" },
                new FoodCatalogItem { Name = "Guava (1)", Keywords = "guava,peru,amrood", Category = "fruit", ServingLabel = "1 medium", ProteinG = 2.0, FiberG = 5.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Top Fiber,Vitamin C" },
                new FoodCatalogItem { Name = "Pomegranate (1 bowl)", Keywords = "pomegranate,anar,dalimb", Category = "fruit", ServingLabel = "1 small bowl", ProteinG = 1.5, FiberG = 3.5, HealthyFat = false, FissureFriendly = true, MicroTags = "Antioxidants,Iron Support" },
                new FoodCatalogItem { Name = "Apple (1)", Keywords = "apple,seb", Category = "fruit", ServingLabel = "1 medium", ProteinG = 0.5, FiberG = 4.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Soluble Fiber (Pectin)" },
                new FoodCatalogItem { Name = "Ripe Banana (1)", Keywords = "banana,ripe,kela", Category = "fruit", ServingLabel = "1 ripe", ProteinG = 1.3, FiberG = 3.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Potassium,Energy (only ripe!)" },
                new FoodCatalogItem { Name = "Watermelon (1 bowl)", Keywords = "watermelon,tarbuj", Category = "fruit", ServingLabel = "1 bowl", ProteinG = 0.9, FiberG = 0.6, HealthyFat = false, FissureFriendly = true, MicroTags = "Hydrating" },
                new FoodCatalogItem { Name = "Eat Better Co Hazelnut Laddoo (1)", Keywords = "hazelnut,eat better,chocolate laddoo", Category = "craving", ServingLabel = "10g laddoo", ProteinG = 1.2, FiberG = 0.8, HealthyFat = true, FissureFriendly = true, MicroTags = "No Added Sugar Sweet" },
                new FoodCatalogItem { Name = "Healthy Master Multigrain Chips (½ pack)", Keywords = "chips,multigrain,healthy master,ragi,jowar,soya,quinoa,pudina", Category = "craving", ServingLabel = "½ pack", ProteinG = 2.5, FiberG = 2.0, HealthyFat = false, FissureFriendly = false, MicroTags = "Pair with water!" },
                new FoodCatalogItem { Name = "Panipuri (5–6 puris)", Keywords = "panipuri,pani puri,golgappa", Category = "craving", ServingLabel = "5–6 puris", ProteinG = 3.0, FiberG = 2.0, HealthyFat = false, FissureFriendly = false, MicroTags = "Chana/Mint Water Boost" },
                new FoodCatalogItem { Name = "Masalapuri (1 plate)", Keywords = "masalapuri,masala puri,chaat", Category = "craving", ServingLabel = "1 plate", ProteinG = 4.5, FiberG = 3.5, HealthyFat = false, FissureFriendly = false, MicroTags = "Peas/Chana Fiber + Water" },
                new FoodCatalogItem { Name = "Roasted Makhana Chaat", Keywords = "makhana,foxnut,chaat", Category = "snack", ServingLabel = "1 bowl", ProteinG = 2.5, FiberG = 2.0, HealthyFat = false, FissureFriendly = true, MicroTags = "Light Crunch" }
            };
            db.FoodCatalog.AddRange(catalog);

            // Weekly Lean PCOS Zero-Equipment Workout Templates
            string Json(params object[] items) => JsonSerializer.Serialize(items);

            db.WorkoutTemplates.AddRange(
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 0, IsPeriodMode = true, IsRestDay = false, DurationMinutes = 12,
                    Title = "Period Mode — Cozy Gentle Flow",
                    Subtitle = "Zero pressure · Rest shield ON",
                    ExercisesJson = Json(
                        new { name = "Seated Cat-Cow Stretch", reps = "1 min", note = "Gentle spine & belly relaxation" },
                        new { name = "Butterfly Pose", reps = "2 min", note = "Slow deep exhales" },
                        new { name = "Supine Knee-to-Chest Hug", reps = "1 min/side", note = "Soothes tummy pinch/gas" },
                        new { name = "Legs Up the Wall", reps = "5–8 min", note = "Pure cortisol calm" }
                    )
                },
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 1, Title = "Lower Body Slow Strength", Subtitle = "PG-friendly · 6:30 PM", DurationMinutes = 22,
                    ExercisesJson = Json(
                        new { name = "Bodyweight Squats", reps = "3 × 12", note = "Slow & controlled" },
                        new { name = "Glute Bridges", reps = "3 × 15", note = "Pause 2s at the top" },
                        new { name = "Reverse Lunges", reps = "3 × 10 / leg", note = "Hold wall/bed if needed" },
                        new { name = "Calf Raises", reps = "3 × 15", note = "Steady breathing" }
                    )
                },
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 2, IsRestDay = true, Title = "Active Rest Day", Subtitle = "Tech park walk covers today!", DurationMinutes = 0,
                    ExercisesJson = Json(
                        new { name = "Normal Tech Park Walks", reps = "4,000–5,000 steps", note = "Already covered on campus!" },
                        new { name = "Optional Neck & Shoulder Roll", reps = "2 min", note = "After closing laptop" }
                    )
                },
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 3, Title = "Upper Body & Core", Subtitle = "PG-friendly · 6:30 PM", DurationMinutes = 22,
                    ExercisesJson = Json(
                        new { name = "Incline Push-ups (Bed/Desk)", reps = "3 × 8–10", note = "Keep core softly braced" },
                        new { name = "Superman Holds", reps = "3 × 20s", note = "Back posture after desk work" },
                        new { name = "Plank", reps = "3 × 20–30s", note = "Knees down is 100% great!" },
                        new { name = "Bird-Dog", reps = "3 × 10 / side", note = "Slow opposite arm & leg" }
                    )
                },
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 4, Title = "Hormone-Calming Yoga", Subtitle = "Evening unwind · 6:30 PM", DurationMinutes = 25,
                    ExercisesJson = Json(
                        new { name = "Slow Surya Namaskar", reps = "4–6 rounds", note = "Easy nasal breathing" },
                        new { name = "Butterfly Pose", reps = "2 min", note = "Gentle pelvic circulation" },
                        new { name = "Garland Pose (Malasana)", reps = "1 min", note = "Great for fissure comfort too" },
                        new { name = "Legs Up the Wall", reps = "5 min", note = "Lower evening cortisol" }
                    )
                },
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 5, Title = "Full-Body Slow Strength", Subtitle = "PG-friendly · 6:30 PM", DurationMinutes = 24,
                    ExercisesJson = Json(
                        new { name = "Sumo Squats", reps = "3 × 12", note = "Wide stance, toes slightly out" },
                        new { name = "Wall Sit", reps = "3 × 30s", note = "Find a quiet PG wall" },
                        new { name = "Glute Bridge March", reps = "3 × 12", note = "Alternate lifting gently" },
                        new { name = "Dead Bug", reps = "3 × 10 / side", note = "Slow lower back hug" }
                    )
                },
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 6, IsRestDay = true, Title = "Cozy Rest & Easy Walk", Subtitle = "Enjoy your weekend", DurationMinutes = 0,
                    ExercisesJson = Json(
                        new { name = "Light Stroll or Rest", reps = "As you feel", note = "Zero guilt rest day" },
                        new { name = "Warm Water & Ripe Fruit", reps = "Anytime", note = "Keep hydration gentle" }
                    )
                },
                new WorkoutTemplate
                {
                    DayOfWeekNumber = 7, IsRestDay = true, Title = "Sunday Reset & Rest", Subtitle = "Recharge for the week", DurationMinutes = 0,
                    ExercisesJson = Json(
                        new { name = "Rest & Prep Seed Box", reps = "5 min", note = "Top up seeds & badam cup" },
                        new { name = "Legs Up the Wall (Optional)", reps = "5 min", note = "Calm Sunday evening" }
                    )
                }
            );

            // Zero-Guilt Cravings & Snack Guide
            db.CravingCards.AddRange(
                new CravingCard { Title = "Panipuri", Category = "Street Food", ZeroGuiltTip = "Ask for more chana/sprouts, less potato, and spicy mint water. Enjoy 5–6 puris guilt-free!", SmartPairing = "Pair with a glass of plain water afterward.", BestTime = "5:00–6:00 PM", Accent = "sage" },
                new CravingCard { Title = "Masalapuri", Category = "Street Food", ZeroGuiltTip = "Keep it light on sev and sweet chutney — peas/chana base actually gives fiber & protein!", SmartPairing = "Best enjoyed around 5–6 PM, followed by water.", BestTime = "5:00–6:00 PM", Accent = "terracotta" },
                new CravingCard { Title = "PG Chaat Swap", Category = "PG Easy", ZeroGuiltTip = "Roasted makhana + chopped onion + tomato + squeeze of lemon + chaat masala.", SmartPairing = "Crunchy, cozy, and super quick in your PG room.", BestTime = "Evening", Accent = "amber" },
                new CravingCard { Title = "Sweet Craving", Category = "Sweet", ZeroGuiltTip = "1–2 Eat Better Co Hazelnut Laddoos (10g each), 1 homemade seed laddoo, OR 1–2 squares of 70% dark chocolate.", SmartPairing = "You do NOT need to skip sweets when colleagues bring them — enjoy mindfully!", BestTime = "Post-lunch / 5 PM", Accent = "blush" },
                new CravingCard { Title = "Crunch Swap", Category = "Crunch", ZeroGuiltTip = "½ pack of Healthy Master Soya / Ragi / Jowar / Quinoa / Pudina chips.", SmartPairing = "Pair with a few almonds or roasted seeds + extra water (dry snacks love water!).", BestTime = "5:00 PM", Accent = "sage" }
            );

            // Warm Rotating Comfort Notes
            db.ComfortNotes.AddRange(
                new ComfortNote { OwnerUserId = her.Id, SenderUserId = partner.Id, MoodContext = "any", IsSystemSeed = true, Message = "You're already doing enough today. Your body loves steadiness, not perfection — take a 2-minute breather and sip some water." },
                new ComfortNote { OwnerUserId = her.Id, SenderUserId = partner.Id, MoodContext = "stressed", IsSystemSeed = true, Message = "Work can wait two minutes while you grab a seed laddoo or fruit. Don't skip your snack, okay? I'm proud of how hard you work." },
                new ComfortNote { OwnerUserId = her.Id, SenderUserId = partner.Id, MoodContext = "pre_period", IsSystemSeed = true, Message = "If today feels heavier or more irritable than usual, it's not you failing — it's just hormones being loud. Be extra soft with yourself today." },
                new ComfortNote { OwnerUserId = her.Id, SenderUserId = partner.Id, MoodContext = "period", IsSystemSeed = true, Message = "Cozy mode is officially on. Warm food, zero pressure, streak shield protected — just take care of you." },
                new ComfortNote { OwnerUserId = her.Id, SenderUserId = partner.Id, MoodContext = "any", IsSystemSeed = true, Message = "Reminder: you do NOT need to lose any more weight. You are nourishing strength, calm energy, and a happier cycle." }
            );

            // Boyfriend-only pre-seeded Period Record: Nov 27, 2026 (approx 27th–28th Nov, ~7 days flow)
            db.PartnerCycleRecords.Add(new PartnerCycleRecord
            {
                OwnerUserId = her.Id,
                LoggedByUserId = partner.Id,
                PeriodStartDate = new DateOnly(2026, 11, 27),
                PeriodEndDate = new DateOnly(2026, 12, 3),
                EstimatedFlowDays = 7,
                IsApproximateDate = true,
                WasDelayed = false,
                Notes = "Pre-seeded initial record: first day approx. Nov 27–28, 2026 (~7 days flow)."
            });

            // Sample Medicines / Topical Care (Boyfriend can edit/add/remove freely!)
            db.Medications.AddRange(
                new MedicationItem
                {
                    OwnerUserId = her.Id, CreatedByUserId = partner.Id,
                    Name = "Morning Supplement (Sample — edit anytime)",
                    ItemType = "oral", TimeWindow = "morning", ScheduledTime = "09:15",
                    Instructions = "Take with breakfast & a glass of water (e.g., Vitamin D3 / B12).",
                    GraceMinutesBeforePartnerAlert = 30, RemainingDays = 24, IsActive = true
                },
                new MedicationItem
                {
                    OwnerUserId = her.Id, CreatedByUserId = partner.Id,
                    Name = "Night Soothing Care (Sample — edit anytime)",
                    ItemType = "topical", TimeWindow = "night", ScheduledTime = "21:45",
                    Instructions = "Apply gently as part of night comfort routine.",
                    GraceMinutesBeforePartnerAlert = 20, RemainingDays = 18, IsActive = true
                }
            );

            await db.SaveChangesAsync();
        }
    }
}
