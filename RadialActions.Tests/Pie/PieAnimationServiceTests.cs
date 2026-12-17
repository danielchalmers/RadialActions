using System.Windows.Media;
using System.Windows.Media.Animation;

namespace RadialActions.Tests;

public class PieAnimationServiceTests
{
    [Fact]
    public void ApplyingCurrentColorDoesNotStartAnAnimation()
    {
        var brush = new SolidColorBrush(Colors.Blue);

        new PieAnimationService().ApplyBrushColor(brush, Colors.Blue, true, TimeSpan.FromSeconds(1), null);

        Assert.False(brush.HasAnimatedProperties);
    }

    [Fact]
    public void ResetCancelsAnAnimationEvenWhenItsCurrentColorMatches()
    {
        var brush = new SolidColorBrush(Colors.Blue);
        var animation = new ColorAnimation
        {
            To = Colors.Red,
            BeginTime = TimeSpan.FromSeconds(1),
        };
        brush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
        Assert.True(brush.HasAnimatedProperties);

        new PieAnimationService().ApplyBrushColor(brush, Colors.Blue, false, TimeSpan.Zero, null);

        Assert.False(brush.HasAnimatedProperties);
        Assert.Equal(Colors.Blue, brush.Color);
    }
}
