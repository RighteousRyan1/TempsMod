using Terraria;

namespace TempsMod; 
public static class Gradient {
    public static float CreateFloat(float value, float min, float max) {
        float mid = (max + min) / 2;
        float returnValue;

        if (value > mid) {
            var thing = 1f - (value - min) / (max - min) * 2;
            returnValue = 1f + thing;
            return Utils.Clamp(returnValue, 0f, 1f);
        }
        returnValue = (value - min) / (max - min) * 2;
        return Utils.Clamp(returnValue, 0f, 1f);
    }
    public static float GradientCapped(float value, float min, float max) {
        if (value > ((min + max) / 2))
            return 1;
        return CreateFloat(value, min, max);
    }
    public static double CreateDouble(double value, double min, double max) {
        double mid = (max + min) / 2;
        double returnValue;

        if (value > mid) {
            var thing = 1f - (value - min) / (max - min) * 2;
            returnValue = 1f + thing;
            return Utils.Clamp(returnValue, 0f, 1f);
        }
        returnValue = (value - min) / (max - min) * 2;
        return Utils.Clamp(returnValue, 0f, 1f);
    }
}
