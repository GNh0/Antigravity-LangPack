using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace LanguagePackSetup.Views
{
    /// <summary>v:Smooth.Value moves a progress bar to a bound value instead of jumping.</summary>
    public static class Smooth
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.RegisterAttached(
            "Value", typeof(double), typeof(Smooth), new PropertyMetadata(0.0, OnValueChanged));

        public static double GetValue(ProgressBar bar)
        {
            return (double)bar.GetValue(ValueProperty);
        }

        public static void SetValue(ProgressBar bar, double value)
        {
            bar.SetValue(ValueProperty, value);
        }

        private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var animation = new DoubleAnimation((double)e.NewValue, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase() };
            ((ProgressBar)sender).BeginAnimation(RangeBase.ValueProperty, animation);
        }
    }
}
