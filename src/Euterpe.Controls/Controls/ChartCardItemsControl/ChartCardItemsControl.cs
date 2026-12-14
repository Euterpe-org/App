namespace Euterpe.Controls;

public sealed class ChartCardItemsControl : ItemsControl
{
    protected override Type StyleKeyOverride => typeof(ItemsControl);

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) =>
        ItemTemplate!.Build(item)!;

    protected override void ClearContainerForItemOverride(Control container) => container.DataContext = null;
}
