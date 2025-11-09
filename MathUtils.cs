using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TempsMod; 
public static class MathUtils {
    public static float RoughStep(float value, float goal, float step) {
        if (value < goal) {
            value += step;

            if (value > goal) {
                return goal;
            }
        }
        else if (value > goal) {
            value -= step;

            if (value < goal) {
                return goal;
            }
        }

        return value;
    }
    public static float SoftStep(float value, float goal, float step) {
        return MathHelper.Lerp(value, goal, MathHelper.Clamp(step, 0f, 1f));
    }
}
