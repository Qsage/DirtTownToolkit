using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Globalization;

namespace DirtTown.Materials.Wpf;
public sealed class ColorPickerWindow : Window
{
    public double[] Selected { get; private set; }
    double hue, saturation, brightness;
    bool syncing;
    readonly Grid plane = new(){Height=205,Cursor=Cursors.Cross};
    readonly Border sample = new(){Height=42,CornerRadius=new CornerRadius(8)};
    readonly TextBox hex = new();
    readonly Slider hueSlider = new(){Minimum=0,Maximum=359.999};
    readonly Canvas markerLayer = new(){IsHitTestVisible=false};
    readonly Ellipse marker = new(){Width=12,Height=12,Stroke=Brushes.White,StrokeThickness=2};
    public ColorPickerWindow(double[] initial)
    {
        Selected=initial.ToArray(); Title="Choose material color"; Width=390; SizeToContent=SizeToContent.Height; ResizeMode=ResizeMode.NoResize; WindowStartupLocation=WindowStartupLocation.CenterOwner; Background=Brush("#11141A"); Foreground=Brushes.White;
        var root=new StackPanel{Margin=new Thickness(16)}; Content=root;
        root.Children.Add(new TextBlock{Text="COLOR PALETTE",FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,10)});
        root.Children.Add(new Border{CornerRadius=new CornerRadius(8),Child=plane,ClipToBounds=true});
        plane.Children.Add(new Rectangle{Fill=new LinearGradientBrush(Colors.White,Colors.Transparent,0)});
        plane.Children.Add(new Rectangle{Fill=new LinearGradientBrush(Colors.Transparent,Colors.Black,90)});
        markerLayer.Children.Add(marker);plane.Children.Add(markerLayer);
        plane.MouseLeftButtonDown+=(_,e)=>{plane.CaptureMouse();Pick(e.GetPosition(plane));};
        plane.MouseMove+=(_,e)=>{if(plane.IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)Pick(e.GetPosition(plane));};
        plane.MouseLeftButtonUp+=(_,e)=>{plane.ReleaseMouseCapture();};plane.SizeChanged+=(_,_)=>{plane.Clip=new RectangleGeometry(new Rect(0,0,plane.ActualWidth,plane.ActualHeight),6,6);MoveMarker();};
        var hueBar=new Border{Height=12,CornerRadius=new CornerRadius(5),Margin=new Thickness(0,12,0,2)};var gradient=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};for(int i=0;i<=6;i++)gradient.GradientStops.Add(new GradientStop(Hsv(i*60%360,1,1),i/6.0));hueBar.Background=gradient;root.Children.Add(hueBar);root.Children.Add(hueSlider);hueSlider.ValueChanged+=(_,_)=>{if(syncing)return;hue=hueSlider.Value;Update();};
        var swatches=new System.Windows.Controls.Primitives.UniformGrid{Columns=8,Margin=new Thickness(0,8,0,8)};foreach(var value in new[]{"#E0C782","#8F8F8C","#966147","#5C5957","#CCE6F7","#EDF2FA","#A84521","#3866AD","#A61AD9","#557755","#FFFFFF","#000000","#FF4444","#FFAA33","#33AAFF","#777777"}){var c=(Color)ColorConverter.ConvertFromString(value);var button=new Button{Background=new SolidColorBrush(c),Height=24,ToolTip=value};button.Click+=(_,_)=>{FromRgb(c.R/255d,c.G/255d,c.B/255d);Update();};swatches.Children.Add(button);}root.Children.Add(swatches);root.Children.Add(sample);root.Children.Add(new TextBlock{Text="HEX (#RRGGBB)",Margin=new Thickness(0,8,0,3)});root.Children.Add(hex);
        hex.TextChanged+=(_,_)=>{if(syncing)return;var t=hex.Text.Trim().TrimStart('#');if(t.Length==6&&uint.TryParse(t,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out var n)){hex.BorderBrush=Brush("#46515E");FromRgb((n>>16)/255d,((n>>8)&255)/255d,(n&255)/255d);Update(false);}else hex.BorderBrush=Brush("#B96666");};
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0)};var cancel=new Button{Content="Cancel",IsCancel=true};var ok=new Button{Content="Apply",IsDefault=true};ok.Click+=(_,_)=>{var t=hex.Text.Trim().TrimStart('#');if(t.Length==6&&uint.TryParse(t,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))DialogResult=true;};buttons.Children.Add(cancel);buttons.Children.Add(ok);root.Children.Add(buttons);FromRgb(initial[0],initial[1],initial[2]);Update();
    }
    static SolidColorBrush Brush(string s)=>new((Color)ColorConverter.ConvertFromString(s));
    void Pick(Point p){if(plane.ActualWidth<=0||plane.ActualHeight<=0)return;saturation=Math.Clamp(p.X/plane.ActualWidth,0,1);brightness=1-Math.Clamp(p.Y/plane.ActualHeight,0,1);Update();}
    void MoveMarker(){Canvas.SetLeft(marker,saturation*plane.ActualWidth-6);Canvas.SetTop(marker,(1-brightness)*plane.ActualHeight-6);}
    void FromRgb(double r,double g,double b){double max=Math.Max(r,Math.Max(g,b)),min=Math.Min(r,Math.Min(g,b)),d=max-min;brightness=max;saturation=max==0?0:d/max;if(d>0){hue=60*(max==r?(g-b)/d:max==g?(b-r)/d+2:(r-g)/d+4);if(hue<0)hue+=360;}}
    static double[] Rgb(double h,double s,double v){double c=v*s,x=c*(1-Math.Abs(h/60%2-1)),m=v-c;double[] a=h<60?[c,x,0]:h<120?[x,c,0]:h<180?[0,c,x]:h<240?[0,x,c]:h<300?[x,0,c]:[c,0,x];return a.Select(n=>n+m).ToArray();}
    static Color Hsv(double h,double s,double v){var a=Rgb(h,s,v);return Color.FromRgb((byte)Math.Round(a[0]*255),(byte)Math.Round(a[1]*255),(byte)Math.Round(a[2]*255));}
    void Update(bool updateHex=true){syncing=true;Selected=Rgb(hue,saturation,brightness);var c=Hsv(hue,saturation,brightness);plane.Background=new SolidColorBrush(Hsv(hue,1,1));sample.Background=new SolidColorBrush(c);hueSlider.Value=hue;if(updateHex){hex.Text=$"#{c.R:X2}{c.G:X2}{c.B:X2}";hex.BorderBrush=Brush("#46515E");}MoveMarker();syncing=false;}
}
