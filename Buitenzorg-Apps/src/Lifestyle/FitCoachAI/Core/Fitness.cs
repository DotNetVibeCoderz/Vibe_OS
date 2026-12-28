using System.Text;

namespace FitCoachAI;

internal sealed record MacroPlan(double Bmi, int Bmr, int Tdee, int TargetKcal, int ProteinG, int CarbsG, int FatG);
internal sealed record WorkoutDay(string DayId, string DayEn, string FocusId, string FocusEn, string MovesId, string MovesEn);

internal static class FitnessEngine
{
    internal static MacroPlan Calculate(double weightKg, double heightCm, int age, int goal, int activityLevel = 2)
    {
        if (weightKg is < 30 or > 220 || heightCm is < 120 or > 230 || age is < 14 or > 90)
            throw new FormatException();
        double bmi = weightKg / Math.Pow(heightCm / 100.0, 2);
        // Mifflin-St Jeor neutral baseline
        int bmr = (int)Math.Round(10.0 * weightKg + 6.25 * heightCm - 5.0 * age - 40.0);
        double mult = activityLevel switch { 0 => 1.2, 1 => 1.375, 2 => 1.55, _ => 1.725 };
        int tdee = (int)Math.Round(bmr * mult);
        int target = goal switch
        {
            0 => Math.Max(1300, tdee - 400), // Fat loss
            1 => tdee + 280,                 // Muscle gain
            _ => tdee                        // Fitness / maintenance
        };
        int protein = (int)Math.Round(weightKg * (goal == 1 ? 2.0 : 1.7));
        int fat = (int)Math.Round(target * 0.27 / 9.0);
        int carbs = Math.Max(60, (target - protein * 4 - fat * 9) / 4);
        return new MacroPlan(bmi, bmr, tdee, target, protein, carbs, fat);
    }

    internal static WorkoutDay[] BuildRoutine(int equip, int goal)
    {
        if (equip == 0) // Bodyweight
        {
            return new[]
            {
                new WorkoutDay("Hari 1", "Day 1", "Dorong & Inti", "Upper Push & Core",
                    "Push-Up 4x12 · Pike Push-Up 3x10 · Tricep Dips Kursi 3x12 · Plank 3x45 dtk",
                    "Push-Ups 4x12 · Pike Push-Ups 3x10 · Chair Dips 3x12 · Plank 3x45s"),
                new WorkoutDay("Hari 2", "Day 2", "Kaki & Kardio", "Lower Body & Cardio",
                    "Bodyweight Squat 4x16 · Reverse Lunge 3x12/kaki · Glute Bridge 3x15 · High Knees 4x40 dtk",
                    "Air Squats 4x16 · Reverse Lunges 3x12/leg · Glute Bridges 3x15 · High Knees 4x40s"),
                new WorkoutDay("Hari 3", "Day 3", "Punggung & Mobilitas", "Pull & Mobility",
                    "Inverted Row / Towel Row 4x12 · Superman Hold 3x30 dtk · Bird-Dog 3x12 · Jalan Cepat 25 mnt",
                    "Towel/Table Rows 4x12 · Superman Hold 3x30s · Bird-Dog 3x12 · Brisk Walk 25 min"),
                new WorkoutDay("Hari 4", "Day 4", goal == 0 ? "HIIT Pembakar Lemak" : "Sirkuit Full Body", goal == 0 ? "HIIT Fat Burn" : "Full-Body Circuit",
                    "Jumping Jacks 4x45 dtk · Mountain Climber 4x30 dtk · Squat Hold 3x40 dtk · Peregangan 10 mnt",
                    "Jumping Jacks 4x45s · Mountain Climbers 4x30s · Wall Sit 3x40s · Stretch 10 min"),
            };
        }
        if (equip == 1) // Dumbbells
        {
            return new[]
            {
                new WorkoutDay("Hari 1", "Day 1", "Tubuh Atas Dorong", "Upper Push",
                    "DB Floor/Bench Press 4x10 · DB Shoulder Press 3x10 · Lateral Raise 3x14 · Plank 3x45 dtk",
                    "DB Chest Press 4x10 · DB Overhead Press 3x10 · Lateral Raises 3x14 · Plank 3x45s"),
                new WorkoutDay("Hari 2", "Day 2", "Kaki & Pinggul", "Lower Strength",
                    "Goblet Squat 4x12 · DB Romanian Deadlift 4x10 · Split Squat 3x10/kaki · Calf Raise 3x15",
                    "Goblet Squats 4x12 · DB Romanian Deadlifts 4x10 · Split Squats 3x10/leg · Calf Raises 3x15"),
                new WorkoutDay("Hari 3", "Day 3", "Tubuh Atas Tarik", "Upper Pull",
                    "Single-Arm DB Row 4x10 · Hammer Curl 3x12 · Rear Delt Fly 3x14 · Dead Bug 3x12",
                    "One-Arm DB Rows 4x10 · Hammer Curls 3x12 · Rear Delt Flyes 3x14 · Dead Bugs 3x12"),
                new WorkoutDay("Hari 4", "Day 4", "Metcon & Inti", "Conditioning & Core",
                    "DB Thruster 3x12 · Farmer Carry 4x40 dtk · Russian Twist 3x20 · Jalan Cepat 20 mnt",
                    "DB Thrusters 3x12 · Farmer Carries 4x40s · Russian Twists 3x20 · Brisk Walk 20 min"),
            };
        }
        // Full Gym
        return new[]
        {
            new WorkoutDay("Hari 1", "Day 1", "Push (Dada/Bahu/Trisep)", "Push (Chest/Shoulders/Tri)",
                "Barbell Bench Press 4x8 · Incline DB Press 3x10 · Cable Lateral Raise 3x15 · Rope Pushdown 3x12",
                "Barbell Bench Press 4x8 · Incline DB Press 3x10 · Cable Lateral Raises 3x15 · Rope Pushdowns 3x12"),
            new WorkoutDay("Hari 2", "Day 2", "Pull (Punggung/Bisep)", "Pull (Back/Biceps)",
                "Lat Pulldown 4x10 · Seated Cable Row 4x10 · Face Pull 3x15 · Barbell/EZ Curl 3x12",
                "Lat Pulldowns 4x10 · Seated Cable Rows 4x10 · Face Pulls 3x15 · EZ-Bar Curls 3x12"),
            new WorkoutDay("Hari 3", "Day 3", "Legs (Kaki & Core)", "Legs & Core",
                "Back Squat / Leg Press 4x10 · Romanian Deadlift 3x10 · Leg Curl 3x12 · Hanging Knee Raise 3x12",
                "Squat / Leg Press 4x10 · Romanian Deadlifts 3x10 · Leg Curls 3x12 · Hanging Knee Raises 3x12"),
            new WorkoutDay("Hari 4", "Day 4", "Kardio Zona 2 & Mobilitas", "Zone 2 Cardio & Mobility",
                "Incline Treadmill / Sepeda Statis 35 mnt (HR 65-75%) · Foam Rolling & Peregangan 15 mnt",
                "Incline Treadmill / Stationary Bike 35 min (Zone 2) · Foam Rolling & Mobility 15 min"),
        };
    }

    internal static string ExportMarkdown(double wt, double ht, int age, int goal, int equip, int logged, bool en)
    {
        var m = Calculate(wt, ht, age, goal);
        var days = BuildRoutine(equip, goal);
        var sb = new StringBuilder();
        sb.AppendLine(en ? "# FitCoachAI — Personal Fitness & Nutrition Plan" : "# FitCoachAI — Program Latihan & Nutrisi Pribadi");
        sb.AppendLine($"- Body: {wt:F1} kg · {ht:F0} cm · {age}y · BMI {m.Bmi:F1}");
        sb.AppendLine($"- Energy: BMR {m.Bmr} kcal · TDEE {m.Tdee} kcal · Target **{m.TargetKcal} kcal/day**");
        sb.AppendLine($"- Macros: Protein {m.ProteinG}g · Carbs {m.CarbsG}g · Fat {m.FatG}g");
        sb.AppendLine($"- Weekly Progress: {logged} / 4 sessions completed");
        sb.AppendLine();
        foreach (var d in days)
            sb.AppendLine($"## {(en ? d.DayEn : d.DayId)} — {(en ? d.FocusEn : d.FocusId)}\n{(en ? d.MovesEn : d.MovesId)}\n");
        return sb.ToString();
    }
}
