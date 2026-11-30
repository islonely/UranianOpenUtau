using System;
using System.Linq;
using System.Reactive.Linq;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using OpenUtau.Core;
using OpenUtau.Core.Tuning;
using OpenUtau.Core.Util;
using ReactiveUI;
using ReactiveUI.Primitives;

namespace OpenUtau.App.Controls {
    class TrackBackground : TemplatedControl {
        public static readonly DirectProperty<TrackBackground, double> TrackHeightProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, double>(
                nameof(TrackHeight),
                o => o.TrackHeight,
                (o, v) => o.TrackHeight = v);
        public static readonly DirectProperty<TrackBackground, double> TrackOffsetProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, double>(
                nameof(TrackOffset),
                o => o.TrackOffset,
                (o, v) => o.TrackOffset = v);
        public static readonly DirectProperty<TrackBackground, bool> IsPianoRollProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, bool>(
                nameof(IsPianoRoll),
                o => o.IsPianoRoll,
                (o, v) => o.IsPianoRoll = v);
        public static readonly DirectProperty<TrackBackground, bool> IsKeyboardProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, bool>(
                nameof(IsKeyboard),
                o => o.IsKeyboard,
                (o, v) => o.IsKeyboard = v);
        public static readonly DirectProperty<TrackBackground, int> KeyProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, int>(
                nameof(Key),
                o => o.Key,
                (o, v) => o.Key = v);
        public static readonly DirectProperty<TrackBackground, UPitchAxis?> AxisProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, UPitchAxis?>(
                nameof(Axis),
                o => o.Axis,
                (o, v) => o.Axis = v);
        public static readonly DirectProperty<TrackBackground, UScale?> ScaleProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, UScale?>(
                nameof(Scale),
                o => o.Scale,
                (o, v) => o.Scale = v);
        public static readonly DirectProperty<TrackBackground, int> ScaleTonicProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, int>(
                nameof(ScaleTonic),
                o => o.ScaleTonic,
                (o, v) => o.ScaleTonic = v);
        public static readonly DirectProperty<TrackBackground, bool> HighlightScaleProperty =
            AvaloniaProperty.RegisterDirect<TrackBackground, bool>(
                nameof(HighlightScale),
                o => o.HighlightScale,
                (o, v) => o.HighlightScale = v);

        public double TrackHeight {
            get => _trackHeight;
            private set => SetAndRaise(TrackHeightProperty, ref _trackHeight, value);
        }
        public double TrackOffset {
            get => _trackOffset;
            private set => SetAndRaise(TrackOffsetProperty, ref _trackOffset, value);
        }
        public bool IsPianoRoll {
            get => _isPianoRoll;
            set => SetAndRaise(IsPianoRollProperty, ref _isPianoRoll, value);
        }
        public bool IsKeyboard {
            get => _isKeyboard;
            set => SetAndRaise(IsPianoRollProperty, ref _isKeyboard, value);
        }
        public int Key {
            get => _key;
            set => SetAndRaise(KeyProperty, ref _key, value);
        }
        public UPitchAxis? Axis {
            get => _axis;
            set => SetAndRaise(AxisProperty, ref _axis, value);
        }
        public UScale? Scale {
            get => _scale;
            set => SetAndRaise(ScaleProperty, ref _scale, value);
        }
        public int ScaleTonic {
            get => _scaleTonic;
            set => SetAndRaise(ScaleTonicProperty, ref _scaleTonic, value);
        }
        public bool HighlightScale {
            get => _highlightScale;
            set => SetAndRaise(HighlightScaleProperty, ref _highlightScale, value);
        }

        private double _trackHeight;
        private double _trackOffset;
        private bool _isPianoRoll;
        private bool _isKeyboard;
        private int _key;
        private UPitchAxis? _axis;
        private UScale? _scale;
        private int _scaleTonic;
        private bool _highlightScale;

        public TrackBackground() {
            MessageBus.Current.Listen<ThemeChangedEvent>()
                .Subscribe(e => InvalidateVisual());
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
            base.OnPropertyChanged(change);
            if (change.Property == TrackHeightProperty ||
                change.Property == TrackOffsetProperty ||
                change.Property == ForegroundProperty ||
                change.Property == KeyProperty ||
                change.Property == AxisProperty ||
                change.Property == ScaleProperty ||
                change.Property == ScaleTonicProperty ||
                change.Property == HighlightScaleProperty) {
                InvalidateVisual();
            }
        }

        int mod(int a, int b){
            return (a % b + b) % b;
        }

        public override void Render(DrawingContext context) {
            if (TrackHeight == 0) {
                return;
            }
            if (Axis != null) {
                RenderUranian(context, Axis);
                return;
            }
            int track = (int)TrackOffset;
            double top = TrackHeight * (track - TrackOffset);
            string[] degreeNames;
            switch(Preferences.Default.DegreeStyle){
                case 1:
                    degreeNames = MusicMath.Solfeges;
                    break;
                case 2:
                    degreeNames = MusicMath.NumberedNotations;
                    break;
                default:
                    degreeNames = Enumerable.Repeat("", 12).ToArray();
                    break;
            }
            while (top < Bounds.Height) {
                bool isAltTrack = IsAltTrack(track) ^ (ThemeManager.IsDarkMode && !IsKeyboard);
                bool isCenterKey = IsKeyboard && IsCenterKey(track);
                var brush = isCenterKey ? ThemeManager.CenterKeyBrush
                    : IsKeyboard ? (isAltTrack ? ThemeManager.BlackKeyBrush : ThemeManager.WhiteKeyBrush)
                    : isAltTrack ? Foreground : Background;
                context.DrawRectangle(
                    brush,
                    null,
                    new Rect(0, (int)top, Bounds.Width, TrackHeight));
                if (IsKeyboard && TrackHeight >= 12) {
                    brush = isCenterKey ? ThemeManager.CenterKeyNameBrush
                        : isAltTrack ? ThemeManager.BlackKeyNameBrush
                            : ThemeManager.WhiteKeyNameBrush;
                    int tone = ViewConstants.MaxTone - 1 - track;
                    string toneName = MusicMath.GetToneName(tone);
                    var toneTextLayout = TextLayoutCache.Get(toneName, brush, 12);
                    var toneTextPosition = new Point(Bounds.Width - 4 - (int)toneTextLayout.Width, (int)(top + (TrackHeight - toneTextLayout.Height) / 2));
                    using (var state = context.PushTransform(Matrix.CreateTranslation(toneTextPosition))) {
                        toneTextLayout.Draw(context, new Point());
                    }
                    //scale degree display
                    int degree = mod(tone - Key, 12);
                    string degreeName = degreeNames[degree];
                    var degreeTextLayout = TextLayoutCache.Get(degreeName, brush, 12);
                    var degreeTextPosition = new Point(4, (int)(top + (TrackHeight - degreeTextLayout.Height) / 2));
                    using (var state = context.PushTransform(Matrix.CreateTranslation(degreeTextPosition))) {
                        degreeTextLayout.Draw(context, new Point());
                    }
                }
                track++;
                top += TrackHeight;
            }
        }

        private void RenderUranian(DrawingContext context, UPitchAxis axis) {
            int track = (int)TrackOffset;
            double top = TrackHeight * (track - TrackOffset);
            while (top < Bounds.Height && track < axis.RowCount) {
                int pitchIndex = axis.PitchIndexForRow(track);
                int period = axis.PeriodForRow(track);
                int step = axis.StepForRow(track);
                bool inScale = Scale == null || !HighlightScale || Scale.Contains(pitchIndex, ScaleTonic);
                var color = axis.ColorForRow(track);
                byte alpha = IsKeyboard
                    ? (byte)(inScale ? 210 : 70)
                    : (byte)(inScale ? 34 : 14);
                var rowBrush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
                context.DrawRectangle(rowBrush, null, new Rect(0, (int)top, Bounds.Width, TrackHeight));

                if (pitchIndex == 0) {
                    var pen = new Pen(ThemeManager.CenterKeyBrush, 2);
                    double boundary = top + TrackHeight;
                    context.DrawLine(pen, new Point(0, (int)boundary), new Point(Bounds.Width, (int)boundary));
                }
                if (step == 0) {
                    var pen = new Pen(ThemeManager.CenterKeyBrush, 1);
                    context.DrawLine(pen, new Point(0, (int)top), new Point(Bounds.Width, (int)top));
                }

                if (IsKeyboard && TrackHeight >= 12) {
                    var textBrush = new SolidColorBrush(Color.FromRgb(color.TextR, color.TextG, color.TextB));
                    string primary = axis.IsTwelveEdo
                        ? axis.ConventionalNameForRow(track) ?? axis.LabelForRow(track)
                        : $"{axis.LabelForRow(track)} {axis.DegreeNumberForRow(track, ScaleTonic)}";
                    string register = axis.IsTwelveEdo ? string.Empty : $"R{period}";
                    var primaryLayout = TextLayoutCache.Get(primary, textBrush, 12);
                    var primaryPosition = new Point(
                        Bounds.Width - 4 - (int)primaryLayout.Width,
                        (int)(top + (TrackHeight - primaryLayout.Height) / 2));
                    using (var state = context.PushTransform(Matrix.CreateTranslation(primaryPosition))) {
                        primaryLayout.Draw(context, new Point());
                    }
                    if (!string.IsNullOrEmpty(register)) {
                        var registerLayout = TextLayoutCache.Get(register, textBrush, 12);
                        var registerPosition = new Point(4, (int)(top + (TrackHeight - registerLayout.Height) / 2));
                        using (var state = context.PushTransform(Matrix.CreateTranslation(registerPosition))) {
                            registerLayout.Draw(context, new Point());
                        }
                    }
                }

                track++;
                top += TrackHeight;
            }
        }

        private bool IsAltTrack(int track) {
            if (!IsPianoRoll) {
                return track % 2 == 1;
            }
            int tone = ViewConstants.MaxTone - 1 - track;
            if (tone < 0) {
                return false;
            }
            return MusicMath.IsBlackKey(tone);
        }

        private bool IsCenterKey(int track) {
            int tone = ViewConstants.MaxTone - 1 - track;
            return MusicMath.IsCenterKey(tone);
        }
    }
}
