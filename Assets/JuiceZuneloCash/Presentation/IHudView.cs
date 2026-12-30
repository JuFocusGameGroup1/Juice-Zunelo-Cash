namespace JuiceZuneloCash.Presentation
{
    /// <summary>HUD 视图接口：Presenter 只通过这个窄接口向视图推送只读快照。</summary>
    public interface IHudView
    {
        void ApplyHud(in HudViewState state);
    }
}
