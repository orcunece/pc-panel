namespace PcPanel.Core;

/// <summary>
/// How setting up the sensor service ended: the exit code of "PcPanel.Sensors.exe --install" and "--remove". The setup
/// program and the settings window read it. The numbers are used in setup/PcPanel.iss too.
/// </summary>
public enum SensorSetup
{
    Done = 0,
    Failed = 1,
    NoAdministrator = 10,
    /// <summary>Not started from Program Files: a normal user could replace files there.</summary>
    WrongFolder = 11,
    /// <summary>The service runs, but PawnIO could not be downloaded.</summary>
    NoDownload = 20,
    /// <summary>The service runs, but the downloaded file was not the expected one and was not started.</summary>
    WrongFile = 21,
    /// <summary>The service runs, but the setup of PawnIO failed.</summary>
    DriverFailed = 22,
    ServiceFailed = 30,
    /// <summary>Done, and Windows must restart first. The number Windows itself uses for this.</summary>
    Restart = 3010,
}

/// <summary>The official setup file of PawnIO. It is downloaded when it is needed: its text does not say that others may pass it on.</summary>
public static class PawnIoFile
{
    public const string Version = "2.2.0";
    public const string Url = "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe";
    public const string Sha256 = "1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032";
    public const int MaxBytes = 32 * 1024 * 1024;

    public static bool IsRight(byte[] file) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(file)) == Sha256;

    /// <summary>What the exit code of the setup means. Null: it worked.</summary>
    public static SensorSetup? Problem(int exitCode) => exitCode switch { 0 => null, 3010 => SensorSetup.Restart, _ => SensorSetup.DriverFailed };
}
