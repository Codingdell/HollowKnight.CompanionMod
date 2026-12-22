using System;
using Satchel.BetterMenus;

namespace CompanionMod
{
    // A whole-number slider that shows its value in other units: value x unit + suffix, for example 4 x 25 = "100%".
    // Moving one step on the keyboard or controller changes the value by one unit.
    internal sealed class StepSlider : CustomSlider
    {
        private readonly int unit;
        private readonly string suffix;

        internal StepSlider(string name, Action<float> store, Func<float> load, int min, int max, int unit, string suffix, string id)
            : base(name, store, load, min, max, true, id)
        {
            this.unit = unit;
            this.suffix = suffix;
        }

        protected override void UpdateValueLabel()
        {
            valueLabel.text = ((int)value * unit) + suffix;
        }
    }
}
