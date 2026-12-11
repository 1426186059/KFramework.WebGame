using Web_Mir2.Shared;

public static class BaseStatCalc
{
    public static int Calculate(global::Web_Mir2.Shared.Protocol.PBaseStat stat, MirClass job, int level)
    {
        int baseValue = stat.Base;
        float gain = stat.Gain;
        float gainRate = stat.GainRate;
        int max = stat.Max;
        StatFormula formula = (StatFormula)stat.FormulaType;

        if (gain == 0)
        {
            return baseValue;
        }

        if (formula == StatFormula.PerLevel)
        {
            return (int)Math.Min(max > 0 ? max : int.MaxValue, baseValue + level * gain);
        }

        if (formula == StatFormula.Health)
        {
            if (job == MirClass.Warrior)
            {
                return (int)Math.Min(max > 0 ? max : int.MaxValue, baseValue + (level / gain + gainRate + level / 20F) * level);
            }

            return (int)Math.Min(max > 0 ? max : int.MaxValue, baseValue + (level / gain + gainRate) * level);
        }

        if (formula == StatFormula.Mana)
        {
            if (job == MirClass.Wizard)
            {
                return (int)Math.Min(max > 0 ? max : int.MaxValue, baseValue + ((level / gain + 2F) * 2.2F * level) + (level * gainRate));
            }

            if (job == MirClass.Taoist)
            {
                return (int)Math.Min(max > 0 ? max : int.MaxValue, (baseValue + level / gain * 2.2F * level) + (level * gainRate));
            }

            return (int)Math.Min(max > 0 ? max : int.MaxValue, baseValue + (level * gain) + (level * gainRate));
        }

        return (int)Math.Min(max > 0 ? max : int.MaxValue, baseValue + (level / gain));
    }
}
