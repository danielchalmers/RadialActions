namespace RadialActions.Tests;

public class PieControlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(nameof(PieAction.IsEnabled))]
    public void GetSliceRefresh_RebuildsLayoutForMembershipOrAllProperties(string propertyName)
    {
        Assert.Equal(PieControl.SliceRefresh.Layout, PieControl.GetSliceRefresh(propertyName));
    }

    [Theory]
    [InlineData(nameof(PieAction.Name))]
    [InlineData(nameof(PieAction.Icon))]
    public void GetSliceRefresh_OnlyReplacesContentForLabelAndIcon(string propertyName)
    {
        Assert.Equal(PieControl.SliceRefresh.Content, PieControl.GetSliceRefresh(propertyName));
    }

    [Theory]
    [InlineData(nameof(PieAction.Type))]
    [InlineData(nameof(PieAction.Parameter))]
    [InlineData(nameof(PieAction.Arguments))]
    [InlineData(nameof(PieAction.WorkingDirectory))]
    [InlineData(nameof(PieAction.Script))]
    [InlineData(nameof(PieAction.RunHidden))]
    public void GetSliceRefresh_SkipsExecutionDetails(string propertyName)
    {
        Assert.Equal(PieControl.SliceRefresh.None, PieControl.GetSliceRefresh(propertyName));
    }
}
