using UnityEngine;
using UnityEngine.UI;

/// <summary>Window with the finances and metrics panel. Opens during play, from the pause menu and from end screens.</summary>
public partial class HUDManager
{
    private GameObject _metricsModal;
    private MetricsView _metrics;

    private void CreateMetricsModal(Transform root)
    {
        RectTransform card = CreateModal(root, "Metrics", 1280f, out _metricsModal);
        // It can open on top of another screen, which must not shine through.
        _metricsModal.GetComponent<Image>().color = new Color(UIFactory.Backdrop.r, UIFactory.Backdrop.g, UIFactory.Backdrop.b, 0.97f);
        _metrics = MetricsView.Create(card, CloseMetrics, ShowServiceFromMetrics);
    }

    public void ToggleMetrics()
    {
        if (IsActive(_metricsModal)) CloseMetrics();
        else OpenMetrics();
    }

    public void OpenMetrics(MetricsView.Tab? tab = null)
    {
        if (_metricsModal == null || IsActive(_briefingModal) || IsActive(_helpModal)) return;
        OpenModal(_metricsModal); // pauses first, so the numbers stand still
        if (tab.HasValue) _metrics.Show(tab.Value);
        else _metrics.Show();
    }

    private void CloseMetrics() => CloseModal(_metricsModal); // whatever was open underneath stays open

    /// <summary>A click on a service in the list leaves all menus and goes there.</summary>
    private void ShowServiceFromMetrics(BaseNode node)
    {
        if (IsEndScreenShown) return;
        CloseMetrics();
        CloseModal(_pauseModal);
        LocateNode(node);
    }
}
