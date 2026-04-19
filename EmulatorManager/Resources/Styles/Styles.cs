using Microsoft.Maui.Controls;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics;

namespace EmulatorManager.Resources.Styles;

public class Styles : ResourceDictionary
{
    public Styles(ResourceDictionary resources)
    {
        var primary = (Color)resources["Primary"];
        var textPrimary = (Color)resources["TextPrimary"];
        var surfaceVariant = (Color)resources["SurfaceVariant"];
        var surfaceDark = (Color)resources["SurfaceDark"];
        var border = (Color)resources["Border"];
        var textSecondary = (Color)resources["TextSecondary"];

        Add("PrimaryButton", new Style(typeof(Button))
        {
            Setters =
            {
                new Setter { Property = Button.BackgroundColorProperty, Value = primary },
                new Setter { Property = Button.TextColorProperty, Value = textPrimary },
                new Setter { Property = Button.CornerRadiusProperty, Value = 8 },
                new Setter { Property = Button.PaddingProperty, Value = new Thickness(16, 10) },
                new Setter { Property = Button.FontSizeProperty, Value = 14.0 },
                new Setter { Property = Button.FontAttributesProperty, Value = FontAttributes.Bold },
            }
        });

        Add("SecondaryButton", new Style(typeof(Button))
        {
            Setters =
            {
                new Setter { Property = Button.BackgroundColorProperty, Value = surfaceVariant },
                new Setter { Property = Button.TextColorProperty, Value = textPrimary },
                new Setter { Property = Button.BorderColorProperty, Value = border },
                new Setter { Property = Button.BorderWidthProperty, Value = 1 },
                new Setter { Property = Button.CornerRadiusProperty, Value = 8 },
                new Setter { Property = Button.PaddingProperty, Value = new Thickness(16, 10) },
                new Setter { Property = Button.FontSizeProperty, Value = 14.0 },
            }
        });

        Add("IconButton", new Style(typeof(Button))
        {
            Setters =
            {
                new Setter { Property = Button.BackgroundColorProperty, Value = surfaceVariant },
                new Setter { Property = Button.CornerRadiusProperty, Value = 8 },
                new Setter { Property = Button.PaddingProperty, Value = new Thickness(10) },
                new Setter { Property = Button.WidthRequestProperty, Value = 40.0 },
                new Setter { Property = Button.HeightRequestProperty, Value = 40.0 },
            }
        });

        Add("HeaderLabel", new Style(typeof(Label))
        {
            Setters =
            {
                new Setter { Property = Label.TextColorProperty, Value = textPrimary },
                new Setter { Property = Label.FontSizeProperty, Value = 20.0 },
                new Setter { Property = Label.FontAttributesProperty, Value = FontAttributes.Bold },
            }
        });

        Add("SubHeaderLabel", new Style(typeof(Label))
        {
            Setters =
            {
                new Setter { Property = Label.TextColorProperty, Value = textPrimary },
                new Setter { Property = Label.FontSizeProperty, Value = 16.0 },
                new Setter { Property = Label.FontAttributesProperty, Value = FontAttributes.Bold },
            }
        });

        Add("BodyLabel", new Style(typeof(Label))
        {
            Setters =
            {
                new Setter { Property = Label.TextColorProperty, Value = textPrimary },
                new Setter { Property = Label.FontSizeProperty, Value = 14.0 },
            }
        });

        Add("CaptionLabel", new Style(typeof(Label))
        {
            Setters =
            {
                new Setter { Property = Label.TextColorProperty, Value = textSecondary },
                new Setter { Property = Label.FontSizeProperty, Value = 12.0 },
            }
        });

        Add("MonospaceLabel", new Style(typeof(Label))
        {
            Setters =
            {
                new Setter { Property = Label.TextColorProperty, Value = textSecondary },
                new Setter { Property = Label.FontSizeProperty, Value = 12.0 },
                new Setter { Property = Label.FontFamilyProperty, Value = "Courier New" },
            }
        });

        var cardStyle = new Style(typeof(Border))
        {
            Setters =
            {
                new Setter { Property = Border.BackgroundColorProperty, Value = surfaceDark },
                new Setter { Property = Border.StrokeProperty, Value = new SolidColorBrush(border) },
                new Setter { Property = Border.StrokeThicknessProperty, Value = 1 },
                new Setter { Property = Border.PaddingProperty, Value = new Thickness(16) },
            }
        };
        Add("Card", cardStyle);

        var cardRoundedStyle = new Style(typeof(Border))
        {
            BasedOn = cardStyle,
        };
        Add("CardRounded", cardRoundedStyle);

        Add("TouchableCardRounded", new Style(typeof(Border)) { BasedOn = cardRoundedStyle });

        Add("Section", new Style(typeof(VerticalStackLayout))
        {
            Setters =
            {
                new Setter { Property = VerticalStackLayout.SpacingProperty, Value = 12.0 },
                new Setter { Property = VerticalStackLayout.PaddingProperty, Value = new Thickness(0) },
            }
        });

        Add("DeviceColumnWidth", 220.0);
    }
}
