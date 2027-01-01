using TaleWorlds.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.GauntletUI.Data;

namespace Crpg.Module.GUI.Captain;

/// <summary>
/// Dropdown for a view that leaves most of the screen to the ones under it. The one of the game needs a view that takes the
/// mouse everywhere: otherwise what is under its list gets the clicks, and the list closes.
/// </summary>
internal class CaptainDropdownWidget : DropdownWidget
{
    /// <summary>Takes the mouse everywhere while the list is open, so that a click elsewhere only closes it.</summary>
    private Widget? _background;

    public CaptainDropdownWidget(UIContext context)
        : base(context)
    {
    }

    protected override void OnUpdate(float dt)
    {
        base.OnUpdate(dt);

        // The list isn't a child of the dropdown, so it isn't hidden with it.
        if (IsOpen && !IsRecursivelyVisible())
        {
            IsOpen = false;
        }
    }

    protected override void OpenPanel()
    {
        if (_background == null)
        {
            _background = new Widget(Context)
            {
                WidthSizePolicy = SizePolicy.StretchToParent,
                HeightSizePolicy = SizePolicy.StretchToParent,
            };

            // The game moves the list out of the movie, where a layer doesn't look for the mouse.
            GetComponent<GauntletView>().GauntletMovie.RootWidget.AddChild(_background);
            ListPanel.ParentWidget = _background;
        }

        _background.IsVisible = true;
        base.OpenPanel();
    }

    protected override void ClosePanel()
    {
        base.ClosePanel();
        _background!.IsVisible = false;
    }
}
