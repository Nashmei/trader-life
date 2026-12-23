// TRADER LIFE - Forces the generated Xcode project to build UNSIGNED.
// No certificate, team, or identity of ours is embedded. The owner signs
// TraderLife-unsigned.ipa with their own certificate on their iPhone.
#if UNITY_IOS
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace TraderLife.Editor
{
    public class UnsignedBuildPostprocessor : IPostprocessBuildWithReport
    {
        public int callbackOrder { get { return 999; } }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS) return;

            string projectPath = PBXProject.GetPBXProjectPath(report.summary.outputPath);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);

            string mainTarget = project.GetUnityMainTargetGuid();
            string frameworkTarget = project.GetUnityFrameworkTargetGuid();

            foreach (string target in new[] { mainTarget, frameworkTarget })
            {
                project.SetBuildProperty(target, "CODE_SIGNING_ALLOWED", "NO");
                project.SetBuildProperty(target, "CODE_SIGNING_REQUIRED", "NO");
                project.SetBuildProperty(target, "CODE_SIGN_IDENTITY", "");
                project.SetBuildProperty(target, "DEVELOPMENT_TEAM", "");
                project.SetBuildProperty(target, "CODE_SIGN_STYLE", "Manual");
                project.SetBuildProperty(target, "PROVISIONING_PROFILE_SPECIFIER", "");
            }

            project.WriteToFile(projectPath);
            Debug.Log("TRADER LIFE: Xcode project set to UNSIGNED (no team/identity). " +
                      "Build with xcodebuild CODE_SIGNING_ALLOWED=NO, package Payload/*.app " +
                      "as TraderLife-unsigned.ipa, then sign with your own certificate.");
        }
    }
}
#endif
