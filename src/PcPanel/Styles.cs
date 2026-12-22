using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;

namespace PcPanel;

/// <summary>The look of all standard controls: settings, menu and tool tips. Loaded once for the program.</summary>
internal static class Styles
{
    private const string Xaml = """
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style TargetType="CheckBox">
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
              <Grid Background="Transparent">
                <Grid.ColumnDefinitions><ColumnDefinition Width="Auto"/><ColumnDefinition Width="*"/></Grid.ColumnDefinitions>
                <Border x:Name="box" Width="18" Height="18" CornerRadius="4" BorderThickness="1" BorderBrush="#80808f" Background="#2b2b31" VerticalAlignment="Center">
                  <Path x:Name="mark" Data="M3.5 8.5 L7 12 L13 4.5" Stroke="#14203a" StrokeThickness="2.2" StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" Visibility="Collapsed"/>
                </Border>
                <ContentPresenter Grid.Column="1" Margin="10,0,0,0" VerticalAlignment="Center"/>
              </Grid>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="box" Property="BorderBrush" Value="#a9c7ff"/></Trigger>
                <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="box" Property="BorderBrush" Value="#ffffff"/><Setter TargetName="box" Property="BorderThickness" Value="2"/></Trigger>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="box" Property="Background" Value="#a9c7ff"/><Setter TargetName="mark" Property="Visibility" Value="Visible"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style x:Key="Plain" TargetType="RepeatButton">
            <Setter Property="Focusable" Value="False"/><Setter Property="IsTabStop" Value="False"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="RepeatButton"><Border Background="Transparent"><Border Height="4" CornerRadius="2" Background="{TemplateBinding Background}"/></Border></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="Slider">
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Slider">
              <Track x:Name="PART_Track" Height="24">
                <Track.DecreaseRepeatButton><RepeatButton Command="Slider.DecreaseLarge" Style="{StaticResource Plain}" Background="#a9c7ff"/></Track.DecreaseRepeatButton>
                <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Ellipse x:Name="dot" Width="16" Height="16" Fill="#a9c7ff" Stroke="#1e1e23" StrokeThickness="2"/>
                  <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="dot" Property="Fill" Value="#d3e2ff"/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command="Slider.IncreaseLarge" Style="{StaticResource Plain}" Background="#4a4a55"/></Track.IncreaseRepeatButton>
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
                <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Margin="3,2,3,2" CornerRadius="3" Background="#80808f"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
                <Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageDownCommand" Style="{StaticResource Page}"/></Track.IncreaseRepeatButton>
              </Track></Border>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ToggleButton" x:Key="ComboFrame">
            <Setter Property="Focusable" Value="False"/><Setter Property="ClickMode" Value="Press"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToggleButton">
              <Border x:Name="b" Background="#2b2b31" BorderBrush="#80808f" BorderThickness="1" CornerRadius="6">
                <Path Data="M0 0 L4 4 L8 0" Stroke="#c9c9d3" StrokeThickness="1.8" StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,1,11,0"/>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#34343c"/></Trigger>
                <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#a9c7ff"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ComboBoxItem">
            <Setter Property="Foreground" Value="#f3f3f5"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBoxItem">
              <Border x:Name="b" Background="Transparent" CornerRadius="4" Padding="10,7,10,7" Margin="4,1,4,1"><ContentPresenter/></Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsSelected" Value="True"><Setter TargetName="b" Property="Background" Value="#a9c7ff"/><Setter Property="Foreground" Value="#14203a"/></Trigger>
                <MultiTrigger><MultiTrigger.Conditions><Condition Property="IsHighlighted" Value="True"/><Condition Property="IsSelected" Value="False"/></MultiTrigger.Conditions><Setter TargetName="b" Property="Background" Value="#3d3d47"/></MultiTrigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ComboBox">
            <Setter Property="Foreground" Value="#f3f3f5"/><Setter Property="MinHeight" Value="34"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ComboBox">
              <Grid>
                <ToggleButton Style="{StaticResource ComboFrame}" IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"/>
                <ContentPresenter Content="{TemplateBinding SelectionBoxItem}" Margin="12,0,28,0" VerticalAlignment="Center" IsHitTestVisible="False"><ContentPresenter.Resources><Style TargetType="TextBlock"><Setter Property="TextTrimming" Value="CharacterEllipsis"/></Style></ContentPresenter.Resources></ContentPresenter>
                <Border x:Name="focus" BorderBrush="#ffffff" BorderThickness="2" CornerRadius="6" IsHitTestVisible="False" Visibility="Collapsed"/>
                <Popup x:Name="PART_Popup" IsOpen="{TemplateBinding IsDropDownOpen}" Placement="Bottom" VerticalOffset="4" AllowsTransparency="True" Focusable="False" PopupAnimation="Fade">
                  <Border x:Name="drop" MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="320" Background="#2b2b31" BorderBrush="#4a4a55" BorderThickness="1" CornerRadius="8" Padding="0,4,0,4">
                    <ScrollViewer VerticalScrollBarVisibility="Auto"><ItemsPresenter/></ScrollViewer>
                  </Border>
                </Popup>
              </Grid>
              <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="focus" Property="Visibility" Value="Visible"/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="TextBox">
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="TextBox">
              <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="6"><ScrollViewer x:Name="PART_ContentHost" Margin="{TemplateBinding Padding}" VerticalAlignment="Center"/></Border>
              <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#a9c7ff"/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ToolTip">
            <Setter Property="Foreground" Value="#f3f3f5"/><Setter Property="FontSize" Value="13"/><Setter Property="FontFamily" Value="Segoe UI Variable Text, Segoe UI, Arial"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ToolTip"><Border Background="#2b2b31" BorderBrush="#4a4a55" BorderThickness="1" CornerRadius="6" Padding="9,5,9,6"><ContentPresenter/></Border></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="ContextMenu">
            <Setter Property="Foreground" Value="#f3f3f5"/><Setter Property="FontSize" Value="14"/><Setter Property="FontFamily" Value="Segoe UI Variable Text, Segoe UI, Arial"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ContextMenu"><Border Background="#2b2b31" BorderBrush="#4a4a55" BorderThickness="1" CornerRadius="8" Padding="5" MinWidth="200"><StackPanel IsItemsHost="True"/></Border></ControlTemplate></Setter.Value></Setter>
          </Style>
          <Style TargetType="MenuItem">
            <Setter Property="Foreground" Value="#f3f3f5"/>
            <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="MenuItem">
              <Border x:Name="b" Background="Transparent" CornerRadius="5" Padding="12,8,12,8"><ContentPresenter ContentSource="Header"/></Border>
              <ControlTemplate.Triggers><Trigger Property="IsHighlighted" Value="True"><Setter TargetName="b" Property="Background" Value="#3d3d47"/></Trigger></ControlTemplate.Triggers>
            </ControlTemplate></Setter.Value></Setter>
          </Style>
        </ResourceDictionary>
        """;

    public static ResourceDictionary Load() => (ResourceDictionary)XamlReader.Parse(Xaml);

    /// <summary>The same colors for the menu of the icon next to the clock.</summary>
    public sealed class TrayMenu() : System.Windows.Forms.ToolStripProfessionalRenderer(new Dark())
    {
        private sealed class Dark : System.Windows.Forms.ProfessionalColorTable
        {
            private static readonly System.Drawing.Color Back = System.Drawing.ColorTranslator.FromHtml("#2b2b31"), Over = System.Drawing.ColorTranslator.FromHtml("#3d3d47"), Edge = System.Drawing.ColorTranslator.FromHtml("#4a4a55");
            public override System.Drawing.Color ToolStripDropDownBackground => Back;
            public override System.Drawing.Color ImageMarginGradientBegin => Back;
            public override System.Drawing.Color ImageMarginGradientMiddle => Back;
            public override System.Drawing.Color ImageMarginGradientEnd => Back;
            public override System.Drawing.Color MenuBorder => Edge;
            public override System.Drawing.Color MenuItemBorder => Over;
            public override System.Drawing.Color MenuItemSelected => Over;
        }
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    public static void DarkTitleBar(Window w)
    {
        int on = 1;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref on, sizeof(int));
    }
}
