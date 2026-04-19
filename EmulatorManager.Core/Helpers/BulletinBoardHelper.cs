using System.Diagnostics;

namespace EmulatorManager.Core.Helpers;

/// <summary>
/// Grants iOS simulator notification permission by directly writing a BBSectionInfo entry
/// into BulletinBoard/VersionedSectionInfo.plist.
///
/// Background: xcrun simctl privacy does not support the "notifications" service — it always
/// fails with "Operation not permitted". Notification authorization on iOS simulators is
/// managed by the BulletinBoard subsystem (not TCC.db). The authorization state is stored
/// as an NSKeyedArchiver-encoded BBSectionInfo object inside VersionedSectionInfo.plist,
/// with BBSectionInfoSettings.authorizationStatus = 2 meaning "authorized".
///
/// Python3 is used to build and write the binary plist (macOS plistlib supports UID/
/// NSKeyedArchiver natively; there is no equivalent in .NET without extra dependencies).
/// </summary>
public static class BulletinBoardHelper
{
    // Python 3 script that writes an authorized BBSectionInfo entry for the given bundle ID.
    // Parameters: plist_path  bundle_id  app_name
    private const string GrantScript = """
        import plistlib, sys, os
        plist_path, bundle_id, app_name = sys.argv[1], sys.argv[2], sys.argv[3]

        if not os.path.exists(plist_path):
            print(f'ERROR: plist not found: {plist_path}', file=sys.stderr)
            sys.exit(1)

        with open(plist_path, 'rb') as f:
            data = plistlib.load(f)

        UID = plistlib.UID
        objects = [
            '$null',
            {   # BBSectionInfo
                'suppressFromSettings': False, 'suppressedSettings': 0, 'isRestricted': False,
                'customSettingsBundle': UID(0), 'isModificationAllowed': False,
                'sectionID': UID(2), 'subsections': UID(0), 'icon': UID(0),
                'displayName': UID(5), '$class': UID(7), 'sectionInfoSettings': UID(3),
                'sectionCategory': 0, 'subsectionPriority': 0, 'managedSectionInfoSettings': UID(0),
                'version': UID(6), 'isAppClip': False, 'appName': UID(5), 'sectionType': 0,
                'factorySectionID': UID(0), 'dataProviderIDs': UID(0),
                'customSettingsDetailControllerClass': UID(0), 'subsectionID': UID(0),
                'hideWeeApp': False, 'pathToWeeAppPluginBundle': UID(0),
            },
            bundle_id,
            {   # BBSectionInfoSettings — authorizationStatus 2 = UNAuthorizationStatusAuthorized
                'userConfiguredTimeSensitiveSetting': False, 'lockScreenSetting': 2,
                'carPlaySetting': 2, 'bulletinGroupingSetting': 0, 'remoteNotificationsSetting': 2,
                'muteAssertion': UID(0), 'announcePriority': 0, 'authorizationExpirationDate': UID(0),
                'directMessagesSettingKey': 0, 'pushSettings': 63, 'authorizationStatus': 2,
                '$class': UID(4), 'userConfiguredDirectMessagesSetting': False,
                'showsInLockScreen': True, 'criticalAlertSetting': 0, 'notificationCenterSetting': 2,
                'prioritizationSetting': 2, 'showsInNotificationCenter': True, 'alertType': 1,
                'showsOnExternalDevices': True, 'announceSetting': 1, 'timeSensitiveSetting': 2,
                'scheduledDeliverySetting': 1, 'contentPreviewSetting': 0, 'summarizationSetting': 2,
                'showsCustomSettingsLink': False, 'lastUserGrantedAuthorizationDate': UID(0),
            },
            {'$classname': 'BBSectionInfoSettings', '$classes': ['BBSectionInfoSettings', 'NSObject']},
            app_name,
            0,
            {'$classname': 'BBSectionInfo', '$classes': ['BBSectionInfo', 'NSObject']},
        ]

        section_bytes = plistlib.dumps({
            '$version': 100000,
            '$archiver': 'NSKeyedArchiver',
            '$top': {'root': UID(1)},
            '$objects': objects,
        }, fmt=plistlib.FMT_BINARY)

        data['sectionInfo'][bundle_id] = section_bytes

        with open(plist_path, 'wb') as f:
            plistlib.dump(data, f, fmt=plistlib.FMT_BINARY)
        """;

    /// <summary>
    /// Writes a BBSectionInfo entry with authorizationStatus=2 (authorized) for the given
    /// bundle ID into the simulator's VersionedSectionInfo.plist.
    /// </summary>
    /// <param name="plistPath">Full path to BulletinBoard/VersionedSectionInfo.plist.</param>
    /// <param name="bundleId">App bundle identifier (e.g. "com.example.app").</param>
    /// <param name="appName">Display name shown in Settings (used as a fallback label).</param>
    /// <param name="error">Error message on failure; null on success.</param>
    /// <returns>True on success.</returns>
    public static bool GrantNotificationPermission(string plistPath, string bundleId, string appName, out string? error)
    {
        if (!File.Exists(plistPath))
        {
            error = $"VersionedSectionInfo.plist not found at: {plistPath}";
            return false;
        }

        var scriptPath = Path.ChangeExtension(Path.GetTempFileName(), ".py");
        try
        {
            File.WriteAllText(scriptPath, GrantScript);

            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "python3",
                    ArgumentList = { scriptPath, plistPath, bundleId, appName },
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false
                }
            };

            process.Start();
            process.WaitForExit(15_000);

            if (process.ExitCode != 0)
            {
                error = process.StandardError.ReadToEnd().Trim();
                if (string.IsNullOrEmpty(error))
                    error = $"python3 exited with code {process.ExitCode}";
                return false;
            }

            error = null;
            return true;
        }
        finally
        {
            File.Delete(scriptPath);
        }
    }
}
