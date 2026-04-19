namespace EmulatorManager.Services.iOS;

public interface IIosLocationService
{
    Task SetLocationAsync(string udid);
}
