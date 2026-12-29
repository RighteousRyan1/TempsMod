using System;
using Terraria;
using Terraria.ModLoader;

namespace TempsMod; 

// units in celcius
public class Climate(Func<bool> cond) {
    readonly Func<bool> _cond = cond;

    // public string Name { get; set; }
    public bool ConditionSatisfied => _cond();

    // default temperature is human body temperature
    public float AcclimatedTemperature { get; set; } = 37f;

    public static float CelciusToFahrenheit(float celcius) => celcius * 1.8f + 32;
    public static float FahrenheitToCelcius(float fahrenheit) => (32 - fahrenheit) * 1.8f;
}
