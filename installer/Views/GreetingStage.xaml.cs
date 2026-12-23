using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LanguagePackSetup.Models;

namespace LanguagePackSetup.Views
{
    /// <summary>
    /// Left side of the window: greetings scattered at random around a large one.
    /// Picking a language makes its greeting fly to the middle while the old one
    /// flies to the place it left. Nothing moves until then.
    /// </summary>
    public partial class GreetingStage : UserControl
    {
        private const double MiddleHeight = 84;
        private const double MiddleFontSize = 46;

        private static readonly Duration Flight = TimeSpan.FromMilliseconds(650);

        /// <summary>The window's font list would draw these with Korean letterforms.</summary>
        private static readonly Dictionary<string, string> OwnFonts = new Dictionary<string, string>
        {
            { "ja", "Yu Gothic UI, Meiryo UI" },
            { "zh-CN", "Microsoft YaHei UI" },
            { "zh-TW", "Microsoft JhengHei UI" }
        };

        /// <summary>Top and bottom colour of the background, one pair per change.</summary>
        private static readonly Color[][] Tones =
        {
            new[] { Color.FromRgb(0x3B, 0x78, 0xFF), Color.FromRgb(0x15, 0x39, 0xAE) },
            new[] { Color.FromRgb(0x5B, 0x6C, 0xFF), Color.FromRgb(0x2A, 0x2C, 0xA8) },
            new[] { Color.FromRgb(0x7A, 0x66, 0xF5), Color.FromRgb(0x3A, 0x26, 0x9C) },
            new[] { Color.FromRgb(0x4A, 0x72, 0xFF), Color.FromRgb(0x1E, 0x33, 0xAB) },
            new[] { Color.FromRgb(0x1F, 0x8F, 0xE0), Color.FromRgb(0x0E, 0x47, 0x98) }
        };

        public static readonly DependencyProperty LanguagesProperty = DependencyProperty.Register(
            "Languages", typeof(IList<LanguageOption>), typeof(GreetingStage));

        public static readonly DependencyProperty SelectedProperty = DependencyProperty.Register(
            "Selected", typeof(LanguageOption), typeof(GreetingStage), new PropertyMetadata(OnSelectedChanged));

        private static readonly DependencyProperty FlightProgressProperty = DependencyProperty.Register(
            "FlightProgress", typeof(double), typeof(GreetingStage), new PropertyMetadata(1.0, OnFlightProgressChanged));

        /// <summary>Seeded by a GUID: the default seed is the clock and repeats within a moment.</summary>
        private readonly Random _random = new Random(Guid.NewGuid().GetHashCode());
        private readonly List<Greeting> _greetings = new List<Greeting>();
        private Greeting _middle;
        private int _tone;

        public GreetingStage()
        {
            InitializeComponent();
            Loaded += GreetingStage_Loaded;
        }

        public IList<LanguageOption> Languages
        {
            get { return (IList<LanguageOption>)GetValue(LanguagesProperty); }
            set { SetValue(LanguagesProperty, value); }
        }

        public LanguageOption Selected
        {
            get { return (LanguageOption)GetValue(SelectedProperty); }
            set { SetValue(SelectedProperty, value); }
        }

        private void GreetingStage_Loaded(object sender, RoutedEventArgs e)
        {
            if (_greetings.Count > 0) return;
            foreach (var language in Languages.Where(l => l.Greeting != null))
            {
                var greeting = new Greeting(language);
                _greetings.Add(greeting);
                Sky.Children.Add(greeting.Block);
            }

            _tone = _random.Next(Tones.Length);
            Top.Color = Tones[_tone][0];
            Bottom.Color = Tones[_tone][1];
            _middle = _greetings.FirstOrDefault(g => g.Language == Selected) ?? _greetings[0];
            _middle.Put(new Place(ActualWidth / 2, ActualHeight / 2, ActualWidth - 48, MiddleFontSize, 0, 1));
            Scatter(_greetings.Where(g => g != _middle).OrderBy(g => _random.Next()).ToList());
        }

        /// <summary>
        /// Throws each greeting at a random free spot, the large ones first. How many
        /// are large, how far they lean and where they crowd differs every time.
        /// </summary>
        private void Scatter(IList<Greeting> greetings)
        {
            const double gap = 2;
            int large = _random.Next(2, 6);
            int medium = large + _random.Next(4, 9);
            double lean = Between(22, 38);
            var crowds = Enumerable.Range(0, 3).Select(i => new Point(Between(0, ActualWidth), Between(0, ActualHeight))).ToList();
            var taken = new List<Rect> { new Rect(0, (ActualHeight - MiddleHeight) / 2, ActualWidth, MiddleHeight) };
            for (int i = 0; i < greetings.Count; i++)
            {
                double fontSize = i < large ? Between(26, 40) : i < medium ? Between(17, 25) : Between(11, 16);
                double angle = Between(-lean, lean);
                double opacity = Between(0.16, 0.72);
                // Large ones may hang over the edge a little.
                double edge = i < large ? -8 : 6;
                bool isCrowding = _random.Next(3) > 0;
                for (int attempt = 1; ; attempt++)
                {
                    // Room for a longer greeting that lands here later.
                    double width = Math.Max(greetings[i].WidthAt(fontSize), 54);
                    var box = Tilted(width, fontSize * 1.3, angle);
                    double x = Between(edge, ActualWidth - edge - box.Width);
                    double y = Between(edge, ActualHeight - edge - box.Height);
                    if (isCrowding && attempt < 300)
                    {
                        var crowd = crowds[i % crowds.Count];
                        x = Math.Max(edge, Math.Min(ActualWidth - edge - box.Width, crowd.X - box.Width / 2 + Between(-90, 90)));
                        y = Math.Max(edge, Math.Min(ActualHeight - edge - box.Height, crowd.Y - box.Height / 2 + Between(-90, 90)));
                    }
                    box.X = x;
                    box.Y = y;
                    bool isFree = !taken.Any(t => t.IntersectsWith(box));
                    if (isFree || attempt == 6000)
                    {
                        greetings[i].Put(new Place(box.X + box.Width / 2, box.Y + box.Height / 2, width, fontSize, angle, isFree ? opacity : 0));
                        box.Inflate(gap, gap);
                        if (isFree) taken.Add(box);
                        break;
                    }
                    if (attempt % 300 == 0)
                    {
                        // Getting crowded: smaller and straighter.
                        fontSize = Math.Max(10.5, fontSize * 0.92);
                        angle *= 0.75;
                    }
                }
            }
        }

        private double Between(double low, double high)
        {
            return low + (high - low) * _random.NextDouble();
        }

        private static Rect Tilted(double width, double height, double angle)
        {
            double sin = Math.Abs(Math.Sin(angle * Math.PI / 180));
            double cos = Math.Cos(angle * Math.PI / 180);
            return new Rect(0, 0, width * cos + height * sin, width * sin + height * cos);
        }

        private static void OnSelectedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            var stage = (GreetingStage)sender;
            if (stage._middle == null) return;
            var greeting = stage._greetings.FirstOrDefault(g => g.Language == e.NewValue);
            if (greeting != null) stage.BringToMiddle(greeting);
        }

        private void BringToMiddle(Greeting greeting)
        {
            if (greeting == _middle) return;
            var middlePlace = _middle.Place;
            foreach (var other in _greetings) other.Stay();
            // The same bend for both, so they pass each other on opposite sides.
            double bend = Between(0.2, 0.42) * (_random.Next(2) == 0 ? 1 : -1);
            _middle.FlyTo(greeting.Place, bend);
            greeting.FlyTo(middlePlace, bend);
            Panel.SetZIndex(_middle.Block, 0);
            Panel.SetZIndex(greeting.Block, 1);
            _middle = greeting;

            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
            BeginAnimation(FlightProgressProperty, new DoubleAnimation(0, 1, Flight) { EasingFunction = ease });
            _tone = (_tone + _random.Next(1, Tones.Length)) % Tones.Length;
            Top.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Tones[_tone][0], Flight) { EasingFunction = ease });
            Bottom.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Tones[_tone][1], Flight) { EasingFunction = ease });
        }

        private static void OnFlightProgressChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        {
            foreach (var greeting in ((GreetingStage)sender)._greetings) greeting.Move((double)e.NewValue);
        }

        private sealed class Place
        {
            public Place(double x, double y, double width, double fontSize, double angle, double opacity)
            {
                X = x;
                Y = y;
                Width = width;
                FontSize = fontSize;
                Angle = angle;
                Opacity = opacity;
            }

            public double X { get; private set; }
            public double Y { get; private set; }

            /// <summary>Longer greetings are made smaller to fit.</summary>
            public double Width { get; private set; }

            public double FontSize { get; private set; }
            public double Angle { get; private set; }
            public double Opacity { get; private set; }
        }

        private sealed class Greeting
        {
            private readonly ScaleTransform _scale = new ScaleTransform();
            private readonly RotateTransform _turn = new RotateTransform();
            private readonly TranslateTransform _shift = new TranslateTransform();
            private readonly Size _size;
            private Point _from;
            private double _fromScale;
            private double _fromAngle;
            private double _bend;
            private double _fromOpacity;
            private Point _now;

            public Greeting(LanguageOption language)
            {
                Language = language;
                Block = new TextBlock
                {
                    Text = language.Greeting,
                    FontSize = MiddleFontSize,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = new TransformGroup { Children = { _scale, _turn, _shift } }
                };
                string font;
                if (OwnFonts.TryGetValue(language.Code, out font)) Block.FontFamily = new FontFamily(font);
                Block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                _size = Block.DesiredSize;
            }

            public LanguageOption Language { get; private set; }
            public TextBlock Block { get; private set; }
            public Place Place { get; private set; }

            private double TargetScale
            {
                get { return Math.Min(Place.FontSize / MiddleFontSize, Place.Width / _size.Width); }
            }

            public double WidthAt(double fontSize)
            {
                return _size.Width * fontSize / MiddleFontSize;
            }

            public void Put(Place place)
            {
                Place = place;
                _now = new Point(place.X, place.Y);
                _scale.ScaleX = TargetScale;
                _turn.Angle = place.Angle;
                Block.Opacity = place.Opacity;
                Stay();
                Move(1);
            }

            /// <summary>Continue from wherever it is now, also in the middle of a flight.</summary>
            public void Stay()
            {
                _from = _now;
                _fromScale = _scale.ScaleX;
                _fromAngle = _turn.Angle;
                _fromOpacity = Block.Opacity;
            }

            public void FlyTo(Place place, double bend)
            {
                _bend = bend;
                Place = place;
            }

            public void Move(double progress)
            {
                double dx = Place.X - _from.X;
                double dy = Place.Y - _from.Y;
                double bend = _bend * Math.Sin(Math.PI * progress);
                _now = new Point(_from.X + dx * progress - dy * bend, _from.Y + dy * progress + dx * bend);
                _shift.X = _now.X - _size.Width / 2;
                _shift.Y = _now.Y - _size.Height / 2;
                _scale.ScaleX = _scale.ScaleY = _fromScale + (TargetScale - _fromScale) * progress;
                _turn.Angle = _fromAngle + (Place.Angle - _fromAngle) * progress;
                Block.Opacity = _fromOpacity + (Place.Opacity - _fromOpacity) * progress;
            }
        }
    }
}
