using System.Diagnostics;
using EmulatorManager.Core.Helpers;
using FluentAssertions;

namespace EmulatorManager.Tests;

/// <summary>
/// Tests for granting notification permission by writing a BBSectionInfo entry into
/// the simulator's BulletinBoard/VersionedSectionInfo.plist.
///
/// Notification authorization is NOT in TCC.db — it lives in the BulletinBoard
/// subsystem under VersionedSectionInfo.plist as NSKeyedArchiver-encoded BBSectionInfo
/// objects, with BBSectionInfoSettings.authorizationStatus = 2 meaning "authorized".
/// </summary>
public class NotificationPermissionGrantTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    public NotificationPermissionGrantTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        Directory.Delete(_tempDir, recursive: true);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    /// <summary>
    /// Creates a minimal VersionedSectionInfo.plist with one seeded app entry
    /// (com.apple.MobileSMS) so the structure is valid before our bundle is added.
    /// </summary>
    private string CreateMinimalPlist()
    {
        var plistPath = Path.Combine(_tempDir, "VersionedSectionInfo.plist");

        var script = """
            import plistlib, sys
            path = sys.argv[1]

            UID = plistlib.UID
            seed_objects = [
                '$null',
                {
                    'suppressFromSettings': False, 'suppressedSettings': 0, 'isRestricted': False,
                    'customSettingsBundle': UID(7), 'isModificationAllowed': False,
                    'sectionID': UID(2), 'subsections': UID(0), 'icon': UID(0),
                    'displayName': UID(5), '$class': UID(9), 'sectionInfoSettings': UID(3),
                    'sectionCategory': 0, 'subsectionPriority': 0, 'managedSectionInfoSettings': UID(0),
                    'version': UID(6), 'isAppClip': False, 'appName': UID(5), 'sectionType': 0,
                    'factorySectionID': UID(0), 'dataProviderIDs': UID(0),
                    'customSettingsDetailControllerClass': UID(8), 'subsectionID': UID(0),
                    'hideWeeApp': False, 'pathToWeeAppPluginBundle': UID(0)
                },
                'com.apple.MobileSMS',
                {
                    'userConfiguredTimeSensitiveSetting': False, 'lockScreenSetting': 2,
                    'carPlaySetting': 2, 'bulletinGroupingSetting': 0, 'remoteNotificationsSetting': 2,
                    'muteAssertion': UID(0), 'announcePriority': 0, 'authorizationExpirationDate': UID(0),
                    'directMessagesSettingKey': 2, 'pushSettings': 63, 'authorizationStatus': 2,
                    '$class': UID(4), 'userConfiguredDirectMessagesSetting': False,
                    'showsInLockScreen': True, 'criticalAlertSetting': 0, 'notificationCenterSetting': 2,
                    'prioritizationSetting': 2, 'showsInNotificationCenter': True, 'alertType': 1,
                    'showsOnExternalDevices': True, 'announceSetting': 2, 'timeSensitiveSetting': 2,
                    'scheduledDeliverySetting': 1, 'contentPreviewSetting': 0, 'summarizationSetting': 2,
                    'showsCustomSettingsLink': False, 'lastUserGrantedAuthorizationDate': UID(0)
                },
                {'$classname': 'BBSectionInfoSettings', '$classes': ['BBSectionInfoSettings', 'NSObject']},
                'Messages',
                0,
                'MessagesNotificationFiltering',
                'MessagesNotificationFilteringController',
                {'$classname': 'BBSectionInfo', '$classes': ['BBSectionInfo', 'NSObject']},
            ]
            seed_bytes = plistlib.dumps({
                '$version': 100000,
                '$archiver': 'NSKeyedArchiver',
                '$top': {'root': UID(1)},
                '$objects': seed_objects
            }, fmt=plistlib.FMT_BINARY)

            plistlib.dump({
                'sectionInfo': {'com.apple.MobileSMS': seed_bytes},
                'sectionInfoVersionNumber': 2
            }, open(path, 'wb'), fmt=plistlib.FMT_BINARY)
            print('created')
            """;

        RunPython(script, plistPath).Should().Be(0, "minimal plist creation must succeed");
        return plistPath;
    }

    private static int RunPython(string script, params string[] args)
    {
        var scriptFile = Path.ChangeExtension(Path.GetTempFileName(), ".py");
        try
        {
            File.WriteAllText(scriptFile, script);
            var psi = new ProcessStartInfo("python3", $"\"{scriptFile}\" " + string.Join(" ", args.Select(a => $"\"{a}\"")))
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            using var p = Process.Start(psi)!;
            p.WaitForExit(15_000);
            return p.ExitCode;
        }
        finally
        {
            File.Delete(scriptFile);
        }
    }

    private static (int authorizationStatus, bool entryExists) ReadAuthorizationStatus(string plistPath, string bundleId)
    {
        var script = """
            import plistlib, sys
            path, bundle_id = sys.argv[1], sys.argv[2]
            with open(path, 'rb') as f:
                data = plistlib.load(f)
            if bundle_id not in data['sectionInfo']:
                print('NOT_FOUND')
                sys.exit(0)
            inner = plistlib.loads(data['sectionInfo'][bundle_id])
            settings = next(o for o in inner['$objects'] if isinstance(o, dict) and 'authorizationStatus' in o)
            print(settings['authorizationStatus'])
            """;

        var scriptFile = Path.ChangeExtension(Path.GetTempFileName(), ".py");
        try
        {
            File.WriteAllText(scriptFile, script);
            var psi = new ProcessStartInfo("python3", $"\"{scriptFile}\" \"{plistPath}\" \"{bundleId}\"")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            using var p = Process.Start(psi)!;
            p.WaitForExit(10_000);
            var output = p.StandardOutput.ReadToEnd().Trim();
            if (output == "NOT_FOUND") return (-1, false);
            return (int.Parse(output), true);
        }
        finally
        {
            File.Delete(scriptFile);
        }
    }

    // ------------------------------------------------------------------
    // Tests
    // ------------------------------------------------------------------

    [Fact]
    public void GrantNotificationPermission_AddsEntryWithAuthorizedStatus()
    {
        var plistPath = CreateMinimalPlist();
        const string bundleId = "com.example.app";
        const string appName = "Example App";

        var result = BulletinBoardHelper.GrantNotificationPermission(plistPath, bundleId, appName, out var error);

        result.Should().BeTrue(because: error ?? "no error");
        var (authStatus, exists) = ReadAuthorizationStatus(plistPath, bundleId);
        exists.Should().BeTrue("entry must be present in sectionInfo");
        authStatus.Should().Be(2, "2 = UNAuthorizationStatusAuthorized");
    }

    [Fact]
    public void GrantNotificationPermission_PreservesExistingEntries()
    {
        var plistPath = CreateMinimalPlist();

        BulletinBoardHelper.GrantNotificationPermission(plistPath, "com.example.app", "Example App", out _);

        // MobileSMS was seeded — must still be there
        var (authStatus, exists) = ReadAuthorizationStatus(plistPath, "com.apple.MobileSMS");
        exists.Should().BeTrue();
        authStatus.Should().Be(2);
    }

    [Fact]
    public void GrantNotificationPermission_WhenPlistMissing_ReturnsFalseWithError()
    {
        var result = BulletinBoardHelper.GrantNotificationPermission(
            "/nonexistent/path/VersionedSectionInfo.plist", "com.example.app", "Example App", out var error);

        result.Should().BeFalse();
        error.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void GrantNotificationPermission_CanBeCalledTwice_IdempotentResult()
    {
        var plistPath = CreateMinimalPlist();
        const string bundleId = "com.example.app";

        BulletinBoardHelper.GrantNotificationPermission(plistPath, bundleId, "Example App", out _);
        var result = BulletinBoardHelper.GrantNotificationPermission(plistPath, bundleId, "Example App", out var error);

        result.Should().BeTrue(because: error ?? "no error");
        var (authStatus, _) = ReadAuthorizationStatus(plistPath, bundleId);
        authStatus.Should().Be(2);
    }
}
