using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using PcPanel.Core;

namespace PcPanel;

/// <summary>The look of all standard controls: settings, menu and tool tips. Their colors follow the theme of the panel.</summary>
internal static class Styles
{
    private const string Xaml = """
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style x:Key="Ring" TargetType="Control"><Setter Property="Template"><Setter.Value><ControlTemplate><Border Margin="-3" CornerRadius="10" BorderThickness="2" BorderBrush="{DynamicResource Ink}"/></ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key="RoundRing" TargetType="Control"><Setter Property="Template"><Setter.Value><ControlTemplate><Border Margin="-3" CornerRadius="14" BorderThickness="2" BorderBrush="{DynamicResource Ink}"/></ControlTemplate></Setter.Value></Setter></Style>
          <Style x:Key="InnerRing" TargetType="Control"><Setter Property="Template"><Setter.Value><ControlTemplate><Border BorderThickness="2" BorderBrush="{DynamicResource Ink}"/></ControlTemplate></Setter.Value></Setter></Style>
          <Style TargetType="CheckBox">
            <Setter Property="FocusVisualStyle" Value="{StaticResource RoundRing}"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
              <Grid Background="Transparent">
                  <Border x:Name="box" Width="38" Height="22" CornerRadius="11" Background="{DynamicResource Edge}">
                    <Ellipse x:Name="dot" Width="16" Height="16" Margin="3" Fill="{DynamicResource Back}" HorizontalAlignment="Left"/>
                  </Border>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="box" Property="Background" Value="{DynamicResource On}"/><Setter TargetName="dot" Property="Fill" Value="{DynamicResource OnInk}"/><Setter TargetName="dot" Property="HorizontalAlignment" Value="Right"/></Trigger>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="box" Property="Opacity" Value="0.85"/></Trigger>
                <Trigger Property="IsEnabled" Value="False"><Setter Property="Opacity" Value="0.45"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Segment" TargetType="RadioButton">
            <Setter Property="FocusVisualStyle" Value="{StaticResource Ring}"/>
            <Setter Property="Foreground" Value="{DynamicResource Ink}"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RadioButton">
              <Grid>
                <Border x:Name="b" Background="{DynamicResource Field}" BorderBrush="{DynamicResource Edge}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}" MinHeight="32" Padding="14,0,14,0"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource Over}"/></Trigger>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource On}"/><Setter Property="Foreground" Value="{DynamicResource OnInk}"/><Setter Property="FontWeight" Value="SemiBold"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Push" TargetType="Button">
            <Setter Property="FocusVisualStyle" Value="{StaticResource Ring}"/>
            <Setter Property="Background" Value="{DynamicResource Field}"/><Setter Property="Foreground" Value="{DynamicResource Ink}"/><Setter Property="BorderBrush" Value="{DynamicResource Edge}"/><Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="14,5,14,5"/><Setter Property="MinHeight" Value="32"/><Setter Property="FontWeight" Value="SemiBold"/><Setter Property="HorizontalAlignment" Value="Left"/><Setter Property="VerticalAlignment" Value="Center"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
              <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="8" Padding="{TemplateBinding Padding}"><ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}"/></Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource Over}"/></Trigger>
                <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.45"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Primary" TargetType="Button" BasedOn="{StaticResource Push}">
            <Setter Property="Background" Value="{DynamicResource On}"/><Setter Property="Foreground" Value="{DynamicResource OnInk}"/><Setter Property="BorderBrush" Value="{DynamicResource On}"/>
            <Style.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{DynamicResource Ink}"/></Trigger></Style.Triggers>
          </Style>
          <Style x:Key="Quiet" TargetType="Button" BasedOn="{StaticResource Push}">
            <Setter Property="Background" Value="Transparent"/><Setter Property="Foreground" Value="{DynamicResource Dim}"/><Setter Property="BorderBrush" Value="Transparent"/><Setter Property="FontWeight" Value="Normal"/><Setter Property="Padding" Value="8,4,8,4"/>
            <Style.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter Property="Foreground" Value="{DynamicResource Ink}"/></Trigger></Style.Triggers>
          </Style>
          <Style x:Key="Tab" TargetType="Button" BasedOn="{StaticResource Quiet}">
            <Setter Property="FocusVisualStyle" Value="{StaticResource InnerRing}"/><Setter Property="HorizontalAlignment" Value="Stretch"/><Setter Property="HorizontalContentAlignment" Value="Left"/><Setter Property="MinHeight" Value="38"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
              <Border x:Name="b" Background="{TemplateBinding Background}" MinHeight="{TemplateBinding MinHeight}"><ContentPresenter Margin="20,0,8,0" VerticalAlignment="Center"/></Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource Picked}"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Plain" TargetType="RepeatButton">
            <Setter Property="Focusable" Value="False"/><Setter Property="IsTabStop" Value="False"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"><Border Height="4" CornerRadius="2" Background="{TemplateBinding Background}"/></Border></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="Slider">
            <Setter Property="FocusVisualStyle" Value="{StaticResource Ring}"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Slider">
              <Track x:Name="PART_Track" Height="24">
                <Track.DecreaseRepeatButton><RepeatButton Command="Slider.DecreaseLarge" Style="{StaticResource Plain}" Background="{DynamicResource On}"/></Track.DecreaseRepeatButton>
                <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Ellipse x:Name="dot" Width="16" Height="16" Fill="{DynamicResource On}" Stroke="{DynamicResource Back}" StrokeThickness="2"/>
                  <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="dot" Property="Width" Value="18"/><Setter TargetName="dot" Property="Height" Value="18"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command="Slider.IncreaseLarge" Style="{StaticResource Plain}" Background="{DynamicResource Edge}"/></Track.IncreaseRepeatButton>
              </Track>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Page" TargetType="RepeatButton">
            <Setter Property="Focusable" Value="False"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"/></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ScrollBar">
            <Setter Property="Width" Value="12"/><Setter Property="MinWidth" Value="12"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar">
              <Border Background="Transparent"><Track x:Name="PART_Track" IsDirectionReversed="True">
                <Track.DecreaseRepeatButton><RepeatButton Command="ScrollBar.PageUpCommand" Style="{StaticResource Page}"/></Track.DecreaseRepeatButton>
                <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Margin="3,2,3,2" CornerRadius="3" Background="{DynamicResource Edge}"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageDownCommand" Style="{StaticResource Page}"/></Track.IncreaseRepeatButton>
              </Track></Border>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ToggleButton" x:Key="ComboFrame">
            <Setter Property="Focusable" Value="False"/><Setter Property="ClickMode" Value="Press"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToggleButton">
              <Border x:Name="b" Background="{DynamicResource Field}" BorderBrush="{DynamicResource Edge}" BorderThickness="1" CornerRadius="8">
                <Path Data="M0 0 L4 4 L8 0" Stroke="{DynamicResource Dim}" StrokeThickness="1.8" StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,1,11,0"/>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource Over}"/></Trigger>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="{DynamicResource On}"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ComboBoxItem">
            <Setter Property="Foreground" Value="{DynamicResource Ink}"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBoxItem">
              <Border x:Name="b" Background="Transparent" CornerRadius="4" Padding="10,7,10,7" Margin="4,1,4,1">
                <DockPanel><TextBlock DockPanel.Dock="Right" Margin="24,0,0,0" Typography.NumeralAlignment="Tabular" Text="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}" x:Name="value"/><ContentPresenter/></DockPanel>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="Tag" Value="{x:Null}"><Setter TargetName="value" Property="Visibility" Value="Collapsed"/></Trigger>
                <Trigger Property="IsSelected" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource On}"/><Setter Property="Foreground" Value="{DynamicResource OnInk}"/></Trigger>
                <MultiTrigger><MultiTrigger.Conditions><Condition Property="IsHighlighted" Value="True"/><Condition Property="IsSelected" Value="False"/></MultiTrigger.Conditions><Setter TargetName="b" Property="Background" Value="{DynamicResource Over}"/></MultiTrigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ComboBox">
            <Setter Property="FocusVisualStyle" Value="{StaticResource Ring}"/><Setter Property="Foreground" Value="{DynamicResource Ink}"/><Setter Property="MinHeight" Value="34"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBox">
              <Grid>
                <ToggleButton Style="{StaticResource ComboFrame}" IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"/>
                <ContentPresenter Content="{TemplateBinding SelectionBoxItem}" Margin="12,0,28,0" VerticalAlignment="Center" IsHitTestVisible="False"><ContentPresenter.Resources><Style TargetType="TextBlock"><Setter Property="TextTrimming" Value="CharacterEllipsis"/></Style></ContentPresenter.Resources></ContentPresenter>
                <Popup x:Name="PART_Popup" IsOpen="{TemplateBinding IsDropDownOpen}" Placement="Bottom" VerticalOffset="4" AllowsTransparency="True" Focusable="False" PopupAnimation="Fade">
                  <Border x:Name="drop" MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="320" Background="{DynamicResource Field}" BorderBrush="{DynamicResource Edge}" BorderThickness="1" CornerRadius="8" Padding="0,4,0,4">
                    <ScrollViewer VerticalScrollBarVisibility="Auto"><ItemsPresenter/></ScrollViewer>
                  </Border>
                </Popup>
              </Grid>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="TextBox">
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TextBox">
              <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="8"><ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}" VerticalAlignment="Center"/></Border>
              <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="{DynamicResource On}"/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ToolTip">
            <Setter Property="Foreground" Value="{DynamicResource Ink}"/><Setter Property="FontSize" Value="13"/><Setter Property="FontFamily" Value="{DynamicResource Letters}"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToolTip"><Border Background="{DynamicResource Field}" BorderBrush="{DynamicResource Edge}" BorderThickness="1" CornerRadius="8" Padding="9,5,9,6"><ContentPresenter/></Border></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ContextMenu">
            <Setter Property="Foreground" Value="{DynamicResource Ink}"/><Setter Property="FontSize" Value="14"/><Setter Property="FontFamily" Value="{DynamicResource Letters}"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ContextMenu"><Border Background="{DynamicResource Field}" BorderBrush="{DynamicResource Edge}" BorderThickness="1" CornerRadius="8" Padding="5" MinWidth="200"><StackPanel IsItemsHost="True"/></Border></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="MenuItem">
            <Setter Property="Foreground" Value="{DynamicResource Ink}"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="MenuItem">
              <Border x:Name="b" Background="Transparent" CornerRadius="5" Padding="12,8,12,8"><ContentPresenter ContentSource="Header"/></Border>
              <ControlTemplate.Triggers><Trigger Property="IsHighlighted" Value="True"><Setter TargetName="b" Property="Background" Value="{DynamicResource Over}"/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
        </ResourceDictionary>
        """;

    public static Skin Now { get; private set; } = Skin.Of(Themes.Get(""));

    public static ResourceDictionary Load()
    {
        var all = (ResourceDictionary)XamlReader.Parse(Xaml);
        all["Letters"] = Look.Shipped;
        Fill(all);
        return all;
    }

    /// <summary>Gives settings, menus and tool tips the colors of a theme. True when they changed.</summary>
    public static bool Use(Theme theme)
    {
        Skin skin = Skin.Of(theme);
        if (skin == Now) return false;
        Now = skin;
        Fill(Application.Current.Resources);
        return true;
    }

    private static void Fill(ResourceDictionary all)
    {
        foreach ((string key, Rgb color) in (ReadOnlySpan<(string, Rgb)>)[("Rail", Now.Rail), ("Back", Now.Back), ("Ink", Now.Ink), ("Dim", Now.Dim), ("Line", Now.Line), ("Field", Now.Field), ("Edge", Now.Edge), ("Picked", Now.Picked), ("On", Now.On), ("OnInk", Now.OnInk), ("Good", Now.Good), ("Yellow", Now.Yellow), ("Red", Now.Red), ("Over", Now.Field.Mix(Now.Ink, 0.08))])
            all[key] = Look.Make(color);
    }

    public static Brush Paint(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>The same colors for the menu of the icon next to the clock.</summary>
    public sealed class TrayMenu() : System.Windows.Forms.ToolStripProfessionalRenderer(new Colors())
    {
        public static System.Drawing.Color Of(Rgb c) => System.Drawing.Color.FromArgb(c.R, c.G, c.B);

        private sealed class Colors : System.Windows.Forms.ProfessionalColorTable
        {
            private readonly System.Drawing.Color back = Of(Now.Field), over = Of(Now.Field.Mix(Now.Ink, 0.08)), edge = Of(Now.Edge);
            public override System.Drawing.Color ToolStripDropDownBackground => back;
            public override System.Drawing.Color ImageMarginGradientBegin => back;
            public override System.Drawing.Color ImageMarginGradientMiddle => back;
            public override System.Drawing.Color ImageMarginGradientEnd => back;
            public override System.Drawing.Color MenuBorder => edge;
            public override System.Drawing.Color MenuItemBorder => over;
            public override System.Drawing.Color MenuItemSelected => over;
        }
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    /// <summary>The title bar in the color of the list of pages; Windows 10 only knows light and dark.</summary>
    public static void TitleBar(Window w)
    {
        nint handle = new WindowInteropHelper(w).Handle;
        if (handle == 0) return;
        int dark = Now.Light ? 0 : 1, back = Now.Rail.R | Now.Rail.G << 8 | Now.Rail.B << 16;
        _ = DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
        _ = DwmSetWindowAttribute(handle, 35, ref back, sizeof(int));
    }
}
