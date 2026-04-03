namespace EditSystem
{
    public interface IEditModeManager
    {
        public void OnEditModeEntered();
        public void OnEditModeExited();

        public void OnModeActivated();
        public void OnModeDeactivated();
    }
}