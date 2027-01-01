using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace TranHoaOSStudio
{
    /// <summary>
    /// Reusable Apple iOS / macOS Dark HIG components:
    /// Grouped cards, animated iOS toggle switches, segmented controls, search inputs,
    /// custom dark scrollbars, colored icon badges, and pill action buttons.
    /// </summary>
    internal static class IosTheme
    {
        public static readonly SolidColorBrush BgCanvas = new SolidColorBrush(Color.FromRgb(10, 10, 13));
        public static readonly SolidColorBrush BgSidebar = new SolidColorBrush(Color.FromRgb(16, 16, 21));
        public static readonly SolidColorBrush BgCard = new SolidColorBrush(Color.FromRgb(25, 25, 31));
        public static readonly SolidColorBrush BgCardHover = new SolidColorBrush(Color.FromRgb(34, 34, 42));
        public static readonly SolidColorBrush BgInput = new SolidColorBrush(Color.FromRgb(17, 17, 22));
        public static readonly SolidColorBrush BgPillInactive = new SolidColorBrush(Color.FromRgb(40, 40, 49));
        public static readonly SolidColorBrush Hairline = new SolidColorBrush(Color.FromRgb(46, 46, 56));
        public static readonly SolidColorBrush TextPrimary = new SolidColorBrush(Color.FromRgb(245, 245, 247));
        public static readonly SolidColorBrush TextSecondary = new SolidColorBrush(Color.FromRgb(148, 148, 156));
        public static readonly SolidColorBrush TextMuted = new SolidColorBrush(Color.FromRgb(108, 108, 118));
        public static SolidColorBrush IosBlue = new SolidColorBrush(Color.FromRgb(10, 132, 255));
        public static readonly SolidColorBrush IosGreen = new SolidColorBrush(Color.FromRgb(48, 209, 88));
        public static readonly SolidColorBrush IosOrange = new SolidColorBrush(Color.FromRgb(255, 159, 10));
        public static readonly SolidColorBrush IosPurple = new SolidColorBrush(Color.FromRgb(191, 90, 242));
        public static readonly SolidColorBrush IosPink = new SolidColorBrush(Color.FromRgb(255, 55, 95));
        public static readonly SolidColorBrush IosTeal = new SolidColorBrush(Color.FromRgb(100, 210, 255));
        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI");

        public static Border CreateCard(UIElement child, Thickness? padding = null)
        {
            var cardBg = new LinearGradientBrush(
                Color.FromRgb(30, 30, 38),
                Color.FromRgb(22, 22, 28),
                90);
            cardBg.Freeze();
            return new Border
            {
                Background = cardBg,
                BorderBrush = Hairline,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Padding = padding ?? new Thickness(16, 5, 16, 5),
                Margin = new Thickness(0, 0, 0, 14),
                Child = child
            };
        }

        public static FrameworkElement WrapCentered(UIElement content, double maxWidth = 1040)
        {
            return new Border
            {
                MaxWidth = maxWidth,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Child = content
            };
        }

        public static TextBlock CreateSectionHeader(string title)
        {
            return new TextBlock
            {
                Text = title.ToUpperInvariant(),
                FontFamily = UiFont,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = TextSecondary,
                Margin = new Thickness(6, 4, 0, 8)
            };
        }

        public static Border CreateStatusChip(string text, Brush fg, Color bgColor)
        {
            return new Border
            {
                Background = new SolidColorBrush(bgColor),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 3, 8, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiFont,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = fg
                }
            };
        }

        public static Border CreateIconBadge(string glyph, Brush bg, double size = 28)
        {
            return new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(7),
                Background = bg,
                Margin = new Thickness(0, 0, 12, 0),
                Child = new TextBlock
                {
                    Text = glyph,
                    FontFamily = new FontFamily("Segoe MDL2 Assets, Segoe UI Symbol"),
                    FontSize = size * 0.48,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }

        public static Border CreatePillButton(string text, Brush bg, Action onClick, bool compact = false)
        {
            var btn = new Border
            {
                Background = bg,
                CornerRadius = new CornerRadius(compact ? 11 : 13),
                Padding = compact ? new Thickness(10, 4, 10, 4) : new Thickness(13, 6, 13, 6),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = text,
                    FontFamily = UiFont,
                    FontSize = compact ? 11.5 : 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White
                }
            };
            btn.MouseEnter += (s, e) => btn.Opacity = 0.85;
            btn.MouseLeave += (s, e) => btn.Opacity = 1.0;
            btn.MouseLeftButtonDown += (s, e) => { e.Handled = true; onClick(); };
            return btn;
        }

        public static Grid CreateSettingRow(string iconGlyph, Brush iconBg, string title, string subtitle, UIElement rightControl, bool showDivider)
        {
            var outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var row = new Grid { Margin = new Thickness(0, 10, 0, 10) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var badge = CreateIconBadge(iconGlyph, iconBg);
            Grid.SetColumn(badge, 0);
            row.Children.Add(badge);

            var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            textStack.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = UiFont,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = TextPrimary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            if (!string.IsNullOrEmpty(subtitle))
            {
                textStack.Children.Add(new TextBlock
                {
                    Text = subtitle,
                    FontFamily = UiFont,
                    FontSize = 11.5,
                    Foreground = TextSecondary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            Grid.SetColumn(textStack, 1);
            row.Children.Add(textStack);

            if (rightControl != null)
            {
                Grid.SetColumn(rightControl, 2);
                row.Children.Add(rightControl);
            }

            Grid.SetRow(row, 0);
            outer.Children.Add(row);

            if (showDivider)
            {
                var div = new Border
                {
                    Height = 1,
                    Background = Hairline,
                    Margin = new Thickness(40, 0, 0, 0)
                };
                Grid.SetRow(div, 1);
                outer.Children.Add(div);
            }

            return outer;
        }

        /// <summary>
        /// Applies a sleek macOS/iOS dark thin scrollbar style (vertical & horizontal) to a Window or ScrollViewer.
        /// </summary>
        public static void ApplyDarkScrollStyle(FrameworkElement host)
        {
            const string xaml = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='{x:Type ScrollBar}'>
  <Setter Property='Background' Value='Transparent'/>
  <Style.Triggers>
    <Trigger Property='Orientation' Value='Vertical'>
      <Setter Property='Width' Value='9'/>
      <Setter Property='MinWidth' Value='9'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='{x:Type ScrollBar}'>
            <Grid Background='Transparent'>
              <Track x:Name='PART_Track' IsDirectionReversed='True'>
                <Track.DecreaseRepeatButton>
                  <RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageUpCommand'/>
                </Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton>
                  <RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageDownCommand'/>
                </Track.IncreaseRepeatButton>
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template>
                      <ControlTemplate TargetType='{x:Type Thumb}'>
                        <Border x:Name='ThumbBar' Background='#66888896' CornerRadius='4' Margin='2,2,2,2'/>
                        <ControlTemplate.Triggers>
                          <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='ThumbBar' Property='Background' Value='#BBAAAABB'/>
                          </Trigger>
                        </ControlTemplate.Triggers>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Trigger>
    <Trigger Property='Orientation' Value='Horizontal'>
      <Setter Property='Height' Value='9'/>
      <Setter Property='MinHeight' Value='9'/>
      <Setter Property='Template'>
        <Setter.Value>
          <ControlTemplate TargetType='{x:Type ScrollBar}'>
            <Grid Background='Transparent'>
              <Track x:Name='PART_Track' IsDirectionReversed='False'>
                <Track.DecreaseRepeatButton>
                  <RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageLeftCommand'/>
                </Track.DecreaseRepeatButton>
                <Track.IncreaseRepeatButton>
                  <RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageRightCommand'/>
                </Track.IncreaseRepeatButton>
                <Track.Thumb>
                  <Thumb>
                    <Thumb.Template>
                      <ControlTemplate TargetType='{x:Type Thumb}'>
                        <Border x:Name='ThumbBar' Background='#66888896' CornerRadius='4' Margin='2,2,2,2'/>
                        <ControlTemplate.Triggers>
                          <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='ThumbBar' Property='Background' Value='#BBAAAABB'/>
                          </Trigger>
                        </ControlTemplate.Triggers>
                      </ControlTemplate>
                    </Thumb.Template>
                  </Thumb>
                </Track.Thumb>
              </Track>
            </Grid>
          </ControlTemplate>
        </Setter.Value>
      </Setter>
    </Trigger>
  </Style.Triggers>
</Style>";
            var sbStyle = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
            host.Resources[typeof(ScrollBar)] = sbStyle;
        }
    }

    /// <summary>
    /// Apple iOS / macOS Segmented Control for switching sub-views cleanly without vertical stacking.
    /// </summary>
    internal sealed class IosSegmentedControl : Border
    {
        public IosSegmentedControl(IList<KeyValuePair<string, string>> segments, string activeKey, Action<string> onSelect)
        {
            Background = new SolidColorBrush(Color.FromRgb(20, 20, 24));
            BorderBrush = IosTheme.Hairline;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(11);
            Padding = new Thickness(3);
            Margin = new Thickness(0, 0, 0, 14);
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Center;

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var seg in segments)
            {
                string key = seg.Key;
                string label = seg.Value;
                bool isActive = string.Equals(key, activeKey, StringComparison.OrdinalIgnoreCase);

                var item = new Border
                {
                    Background = isActive ? new SolidColorBrush(Color.FromRgb(48, 48, 56)) : Brushes.Transparent,
                    BorderBrush = isActive ? new SolidColorBrush(Color.FromRgb(66, 66, 76)) : Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(13, 5, 13, 5),
                    Margin = new Thickness(1, 0, 1, 0),
                    Cursor = Cursors.Hand,
                    Child = new TextBlock
                    {
                        Text = label,
                        FontFamily = IosTheme.UiFont,
                        FontSize = 12.5,
                        FontWeight = isActive ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = isActive ? IosTheme.TextPrimary : IosTheme.TextSecondary
                    }
                };
                if (!isActive)
                {
                    item.MouseEnter += (s, e) => item.Background = new SolidColorBrush(Color.FromRgb(30, 30, 36));
                    item.MouseLeave += (s, e) => item.Background = Brushes.Transparent;
                }
                item.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    if (!isActive && onSelect != null) onSelect(key);
                };
                row.Children.Add(item);
            }
            Child = row;
        }
    }

    /// <summary>
    /// Clean iOS-style Search Box with magnifying glass icon, placeholder text, and clear button.
    /// </summary>
    internal sealed class IosSearchBox : Border
    {
        public readonly TextBox Input;
        private readonly TextBlock _placeholder;
        private readonly TextBlock _clearBtn;

        public event Action<string> QueryChanged;
        public event Action<string> QuerySubmitted;

        public string Text
        {
            get { return Input.Text; }
            set { Input.Text = value ?? ""; }
        }

        public IosSearchBox(string placeholderText, string initialText = "")
        {
            Background = IosTheme.BgInput;
            BorderBrush = IosTheme.Hairline;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(10);
            Padding = new Thickness(10, 0, 8, 0);
            Height = 36;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new TextBlock
            {
                Text = "\uE721",
                FontFamily = new FontFamily("Segoe MDL2 Assets, Segoe UI Symbol"),
                FontSize = 13,
                Foreground = IosTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(icon, 0);
            grid.Children.Add(icon);

            var boxHost = new Grid { VerticalAlignment = VerticalAlignment.Center };
            _placeholder = new TextBlock
            {
                Text = placeholderText,
                FontFamily = IosTheme.UiFont,
                FontSize = 13,
                Foreground = IosTheme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Margin = new Thickness(2, 0, 0, 0)
            };
            Input = new TextBox
            {
                Text = initialText ?? "",
                FontFamily = IosTheme.UiFont,
                FontSize = 13,
                Foreground = IosTheme.TextPrimary,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CaretBrush = IosTheme.IosBlue,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0)
            };
            boxHost.Children.Add(_placeholder);
            boxHost.Children.Add(Input);
            Grid.SetColumn(boxHost, 1);
            grid.Children.Add(boxHost);

            _clearBtn = new TextBlock
            {
                Text = "✕",
                FontFamily = IosTheme.UiFont,
                FontSize = 11.5,
                Foreground = IosTheme.TextSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Padding = new Thickness(6, 4, 4, 4),
                Visibility = Visibility.Collapsed
            };
            _clearBtn.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                Input.Text = "";
                Input.Focus();
            };
            Grid.SetColumn(_clearBtn, 2);
            grid.Children.Add(_clearBtn);

            Action syncVisuals = () =>
            {
                bool empty = string.IsNullOrEmpty(Input.Text);
                _placeholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                _clearBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            };
            syncVisuals();

            Input.TextChanged += (s, e) =>
            {
                syncVisuals();
                if (QueryChanged != null) QueryChanged(Input.Text);
            };
            Input.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter && QuerySubmitted != null) QuerySubmitted(Input.Text);
            };
            Input.GotFocus += (s, e) => BorderBrush = IosTheme.IosBlue;
            Input.LostFocus += (s, e) => BorderBrush = IosTheme.Hairline;

            Child = grid;
        }
    }

    internal sealed class IosToggleSwitch : Grid
    {
        private readonly Border _track;
        private readonly Ellipse _thumb;
        private readonly TranslateTransform _shift;
        private bool _isOn;

        public event Action<bool> Toggled;

        public bool IsOn
        {
            get { return _isOn; }
            set { SetState(value, false); }
        }

        public IosToggleSwitch(bool initialState)
        {
            Width = 46;
            Height = 26;
            Cursor = Cursors.Hand;
            VerticalAlignment = VerticalAlignment.Center;

            _track = new Border
            {
                Width = 46,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(Color.FromRgb(57, 57, 61))
            };

            _shift = new TranslateTransform(2, 0);
            _thumb = new Ellipse
            {
                Width = 22,
                Height = 22,
                Fill = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransform = _shift
            };

            Children.Add(_track);
            Children.Add(_thumb);

            SetState(initialState, false);

            MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                SetState(!_isOn, true);
                if (Toggled != null) Toggled(_isOn);
            };
        }

        private void SetState(bool on, bool animate)
        {
            _isOn = on;
            var targetColor = on ? Color.FromRgb(48, 209, 88) : Color.FromRgb(57, 57, 61);
            double targetX = on ? 22.0 : 2.0;

            if (animate)
            {
                _shift.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(160))
                    {
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                    });
                var brush = _track.Background as SolidColorBrush;
                if (brush == null || brush.IsFrozen)
                {
                    brush = new SolidColorBrush(targetColor);
                    _track.Background = brush;
                }
                else
                {
                    brush.BeginAnimation(SolidColorBrush.ColorProperty,
                        new ColorAnimation(targetColor, TimeSpan.FromMilliseconds(160)));
                }
            }
            else
            {
                _shift.BeginAnimation(TranslateTransform.XProperty, null);
                _shift.X = targetX;
                _track.Background = new SolidColorBrush(targetColor);
            }
        }
    }

    /// <summary>
    /// Apple Watch / iOS Bento Circular Ring Gauge (pure vector ArcSegment with rounded caps).
    /// </summary>
    internal sealed class IosRingGauge : Grid
    {
        private readonly System.Windows.Shapes.Path _arcPath;
        private readonly TextBlock _valueText;
        private readonly TextBlock _subText;
        private readonly double _radius;
        private readonly double _center;

        public IosRingGauge(string title, Color startColor, Color endColor, double size = 104)
        {
            Width = size + 64;
            HorizontalAlignment = HorizontalAlignment.Center;

            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            var ringGrid = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };
            double stroke = 8.5;
            _center = size / 2.0;
            _radius = (size - stroke) / 2.0;

            // Background track circle
            ringGrid.Children.Add(new Ellipse
            {
                Width = size - stroke,
                Height = size - stroke,
                Stroke = new SolidColorBrush(Color.FromArgb(42, 255, 255, 255)),
                StrokeThickness = stroke
            });

            _arcPath = new System.Windows.Shapes.Path
            {
                Stroke = new LinearGradientBrush(startColor, endColor, 45),
                StrokeThickness = stroke,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            ringGrid.Children.Add(_arcPath);

            _valueText = new TextBlock
            {
                Text = "0%",
                FontFamily = IosTheme.UiFont,
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = IosTheme.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ringGrid.Children.Add(_valueText);

            stack.Children.Add(ringGrid);
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = IosTheme.UiFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = IosTheme.TextPrimary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 2)
            });

            _subText = new TextBlock
            {
                Text = "",
                FontFamily = IosTheme.UiFont,
                FontSize = 11,
                Foreground = IosTheme.TextSecondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            stack.Children.Add(_subText);

            Children.Add(stack);
            SetPercent(0, "");
        }

        public void SetPercent(double percent, string subtitle)
        {
            double clamped = Math.Max(0.0, Math.Min(99.9, percent));
            _valueText.Text = Math.Round(percent, 0) + "%";
            _subText.Text = subtitle;

            if (clamped < 0.5)
            {
                _arcPath.Data = null;
                return;
            }

            double angle = (clamped / 100.0) * 360.0;
            double startRad = -Math.PI / 2.0;
            double endRad = startRad + (angle * Math.PI / 180.0);

            var startPt = new Point(_center + _radius * Math.Cos(startRad), _center + _radius * Math.Sin(startRad));
            var endPt = new Point(_center + _radius * Math.Cos(endRad), _center + _radius * Math.Sin(endRad));

            var fig = new PathFigure { StartPoint = startPt, IsClosed = false };
            fig.Segments.Add(new ArcSegment
            {
                Point = endPt,
                Size = new Size(_radius, _radius),
                IsLargeArc = angle > 180.0,
                SweepDirection = SweepDirection.Clockwise
            });
            var geom = new PathGeometry();
            geom.Figures.Add(fig);
            _arcPath.Data = geom;
        }
    }

    /// <summary>
    /// Smooth Apple iOS-style pill slider with filled accent track and circular white thumb.
    /// </summary>
    internal sealed class IosSlider : Border
    {
        private readonly double _min;
        private readonly double _max;
        private readonly Border _fill;
        private readonly Ellipse _thumb;
        private readonly Canvas _canvas;
        private double _value;
        private bool _dragging;

        public event Action<double> ValueChanged;

        public double Value
        {
            get { return _value; }
            set
            {
                double clamped = Math.Max(_min, Math.Min(_max, value));
                if (Math.Abs(clamped - _value) < 0.001) return;
                _value = clamped;
                UpdateVisual();
            }
        }

        public IosSlider(double min, double max, double initial, double width = 180, Color? accent = null)
        {
            _min = min;
            _max = max;
            _value = Math.Max(min, Math.Min(max, initial));

            Width = width;
            Height = 24;
            Background = Brushes.Transparent;
            Cursor = Cursors.Hand;
            VerticalAlignment = VerticalAlignment.Center;

            Color c = accent ?? Color.FromRgb(10, 132, 255);
            _canvas = new Canvas { Width = width, Height = 24, ClipToBounds = false };

            var track = new Border
            {
                Width = width,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(Color.FromRgb(48, 48, 58))
            };
            Canvas.SetTop(track, 9);
            _canvas.Children.Add(track);

            _fill = new Border
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush(c)
            };
            Canvas.SetTop(_fill, 9);
            _canvas.Children.Add(_fill);

            _thumb = new Ellipse
            {
                Width = 16,
                Height = 16,
                Fill = Brushes.White,
                Stroke = new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)),
                StrokeThickness = 1
            };
            Canvas.SetTop(_thumb, 4);
            _canvas.Children.Add(_thumb);

            Child = _canvas;
            UpdateVisual();

            MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                _dragging = true;
                CaptureMouse();
                ApplyMouseX(e.GetPosition(_canvas).X);
            };
            MouseMove += (s, e) =>
            {
                if (_dragging)
                    ApplyMouseX(e.GetPosition(_canvas).X);
            };
            MouseLeftButtonUp += (s, e) =>
            {
                if (_dragging)
                {
                    _dragging = false;
                    ReleaseMouseCapture();
                }
            };
        }

        private void ApplyMouseX(double x)
        {
            double ratio = Math.Max(0.0, Math.Min(1.0, x / Width));
            double raw = _min + ratio * (_max - _min);
            double snapped = Math.Round(raw / 5.0) * 5.0;
            snapped = Math.Max(_min, Math.Min(_max, snapped));
            if (Math.Abs(snapped - _value) >= 0.01)
            {
                _value = snapped;
                UpdateVisual();
                var handler = ValueChanged;
                if (handler != null) handler(_value);
            }
        }

        private void UpdateVisual()
        {
            double ratio = (_max > _min) ? (_value - _min) / (_max - _min) : 0.0;
            double px = ratio * Width;
            _fill.Width = Math.Max(6, px);
            Canvas.SetLeft(_thumb, Math.Max(0, Math.Min(Width - 16, px - 8)));
        }
    }
}
