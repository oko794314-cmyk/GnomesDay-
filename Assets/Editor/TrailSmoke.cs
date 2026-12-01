using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GnomesDay.Editor
{
    [InitializeOnLoad]
    public static class TrailSmoke
    {
        private const string Key = "GnomesDay.JuniperSmoke";
        private static RowanTraversal rowan;
        private static double started;
        private static int stage;
        private static Vector3 start;
        private static bool jumping, dustSeen, climbSeen;
        private static bool ledgeSeen, tumbleSeen, staminaUsed, recoverySeen, forwardGrip;
        private static Rigidbody torso;
        private static ForageItem packedProbe;
        private static TrailCargo cargoProbe;
        private static Vector3 packedStart;
        private static Vector3 firstImpact;
        private static float standingHeight;
        private static bool impactMoved;
        private static float staminaAtGrip;
        private static float closestHands = -10;
        private static float peak, climbPeak;

        static TrailSmoke()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TrailBuilder.ScenePath);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || !SmokeWarmup.Ready()) return;
            try
            {
                if (!rowan)
                {
                    rowan = Object.FindFirstObjectByType<RowanTraversal>();
                    if (!rowan) throw new Exception("Missing Rowan");
                    torso = GameObject.Find("Torso spring / rigidbody").GetComponent<Rigidbody>();
                    var arm = GameObject.Find("Left shoulder / rigidbody").GetComponent<Rigidbody>();
                    Require(!arm.isKinematic && arm.GetComponent<ConfigurableJoint>() != null, "live rigidbody limb");
                    var look = rowan.GetComponent<RowanLook>();
                    look.ApplyAngles(new Vector2(16, 28));
                    Require(Quaternion.Angle(look.head.localRotation, Quaternion.Euler(16, 28, 0)) < .5f &&
                        GameObject.Find("Hood spring / rigidbody") == null, "replicable head pose and attached hood");
                    look.ApplyAngles(Vector2.zero);
                    var camera = Camera.main;
                    Require(camera.cullingMask == (camera.cullingMask & ~(1 << 2)), "first-person avatar masking");
                    ForageItem item = GameObject.Find("Amanita / physical forage").GetComponent<ForageItem>();
                    Require(item && !item.Body.isKinematic && item.GetComponentsInChildren<MeshRenderer>().Length >= 14,
                        "physical mushroom with sculpted cap and flecks");
                    Vector3 previousPosition = camera.transform.position;
                    Quaternion previousRotation = camera.transform.rotation;
                    camera.transform.position = rowan.transform.position + Vector3.up * 1.08f;
                    camera.transform.LookAt(item.transform.position + Vector3.up * .43f);
                    TrailCargo cargo = rowan.GetComponent<TrailCargo>();
                    Require(cargo.TryPickupAtLook() && cargo.HandsFull && item.Owner == cargo, "look-targeted pickup");
                    cargo.TogglePack();
                    Require(cargo.SlotCount == 4 && cargo.MoveSlot(0, 3) && cargo.ItemAt(3) == item &&
                        cargo.ItemAt(0) == null && cargo.MoveSlot(3, 0), "four slots and item moves");
                    Require(item.Body.isKinematic && item.transform.IsChildOf(rowan.PackSkin) && cargo.CarriedMass > .8f,
                        "fitted backpack mount retains item weight");
                    int mask = camera.cullingMask;
                    camera.cullingMask = ~0;
                    camera.transform.position = rowan.transform.position + new Vector3(2.05f, 1.45f, -2.65f);
                    camera.transform.LookAt(rowan.transform.position + Vector3.up * .83f);
                    Capture("Juniper Trail - Forage Sling.png");
                    camera.cullingMask = mask;
                    packedProbe = item;
                    cargoProbe = cargo;
                    packedStart = item.transform.position;
                    camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                    started = EditorApplication.timeSinceStartup;
                    start = rowan.transform.position;
                    rowan.PreviewInput = () =>
                    {
                        bool jump = stage == 2 && !jumping && EditorApplication.timeSinceStartup - started > .17;
                        if (jump) jumping = true;
                        return (stage == 0 || stage == 1 || stage == 3 || stage == 7 ? Vector2.up : Vector2.zero,
                            stage == 1 || stage == 7, stage == 3 || stage == 4, jump);
                    };
                    rowan.PreviewCrouch = () => stage == 7;
                    standingHeight = rowan.GetComponent<CharacterController>().height;
                }
                double elapsed = EditorApplication.timeSinceStartup - started;
                if (stage == 0 && elapsed > 1.1)
                {
                    Require(rowan.transform.position.z > start.z + 1.4f, "walking displacement");
                    Require(Vector3.Distance(packedStart, packedProbe.Body.position) > 1.2f &&
                        Vector3.Distance(packedProbe.Body.position, rowan.PackSkin.position) < .65f,
                        "packed item follows the moving avatar");
                    Next();
                }
                else if (stage == 1)
                {
                    dustSeen |= rowan.dust.particleCount > 0;
                    if (elapsed > .66)
                    {
                        Require(rowan.transform.position.z > start.z + 2.1f && dustSeen, "sprint displacement and dust");
                        Require(rowan.Stamina < .99f, "sprint spends shared stamina");
                        cargoProbe.Retrieve(0);
                        Require(cargoProbe.HandsFull && !packedProbe.Body.isKinematic && packedProbe.transform.parent == null, "retrieve from backpack");
                        cargoProbe.Drop();
                        Require(!cargoProbe.HandsFull && packedProbe.Owner == null && !packedProbe.Body.isKinematic, "E drop restores free physics");
                        packedProbe.Body.position = rowan.transform.position + Vector3.right * 2 + Vector3.up * .1f;
                        packedProbe.Body.linearVelocity = Vector3.zero;
                        rowan.ResetForProbe(new Vector3(.15f, .075f, -6.1f));
                        Capture();
                        Next();
                    }
                }
                else if (stage == 2)
                {
                    peak = Mathf.Max(peak, rowan.transform.position.y);
                    if (elapsed > 1.12)
                    {
                        Require(peak > start.y + .7f && Mathf.Abs(rowan.transform.position.y - start.y) < .2f &&
                            rowan.Health == 1 && !rowan.IsTumbling,
                            $"safe jump and landing (peak {peak:F2}, start {start.y:F2}, end {rowan.transform.position.y:F2})");
                        var rock = GameObject.Find("Climb / 3").transform;
                        rowan.ResetForProbe(new Vector3(rock.position.x, .08f, rock.position.z - 1.46f));
                        Next();
                    }
                }
                else if (stage == 3)
                {
                    if (!climbSeen && rowan.IsClimbing) staminaAtGrip = rowan.Stamina;
                    climbSeen |= rowan.IsClimbing;
                    if (rowan.IsClimbing) CheckGrip();
                    staminaUsed |= climbSeen && rowan.Stamina < staminaAtGrip - .002f && rowan.ShowStamina;
                    climbPeak = Mathf.Max(climbPeak, rowan.transform.position.y);
                    ledgeSeen |= climbSeen && rowan.GetComponent<CharacterController>().isGrounded &&
                        rowan.transform.position.y > 1.5f && !rowan.IsClimbing;
                    if (elapsed > 2.35)
                    {
                        Require(climbSeen && climbPeak > 1.1f, "vertical climbing");
                        Require(ledgeSeen, "mantle onto ledge");
                        var rock = GameObject.Find("Climb / 3").transform;
                        rowan.ResetForProbe(new Vector3(rock.position.x, .47f, rock.position.z - 1.33f));
                        Next();
                    }
                }
                else if (stage == 4)
                {
                    if (rowan.IsClimbing) CheckGrip();
                    staminaUsed |= rowan.IsClimbing && rowan.Stamina < .96f && rowan.ShowStamina;
                    if (rowan.Stamina < .001f && !rowan.IsClimbing)
                    {
                        Require(staminaUsed, "climb stamina drain");
                        Require(forwardGrip, $"both hands reach forward ({closestHands:F2} m)");
                        Require(!rowan.IsClimbing, "exhaustion releases grip");
                        Next();
                    }
                    else if (elapsed > 11)
                        throw new Exception($"Juniper smoke failed: exhaustion, stamina {rowan.Stamina:F2}, " +
                            $"position {rowan.transform.position}, hands {closestHands:F2}");
                }
                else if (stage == 5 && elapsed > .85)
                {
                        rowan.ResetForProbe(new Vector3(0, 4.5f, -4f));
                        Camera.main.GetComponent<TrailAtmosphere>().Night = true;
                        Next();
                }
                else if (stage == 6)
                {
                    if (rowan.IsTumbling)
                    {
                        if (!tumbleSeen) firstImpact = torso.position;
                        tumbleSeen = true;
                        impactMoved |= !torso.isKinematic && torso.useGravity &&
                            Vector3.Distance(firstImpact, torso.position) > .16f;
                    }
                    recoverySeen |= rowan.IsRecovering;
                    if (elapsed > 3.05)
                    {
                        Require(tumbleSeen && impactMoved && recoverySeen && !rowan.IsTumbling && !rowan.IsRecovering,
                            "dynamic hard fall and smooth return to control");
                        Require(firstImpact.y > 1.3f, "ragdoll activated above the ground");
                        Require(rowan.Health < .95f && rowan.Health > .4f, "high fall deals partial health damage");
                        Require(Camera.main.backgroundColor.b < .22f, "night transition");
                        Capture("Juniper Trail - Night.png");
                        rowan.ResetForProbe(new Vector3(0, .075f, -7f));
                        Next();
                    }
                }
                else if (stage == 7 && elapsed > .85)
                {
                    float distance = Vector3.ProjectOnPlane(rowan.transform.position - start, Vector3.up).magnitude;
                    Require(rowan.GetComponent<CharacterController>().height < standingHeight - .15f &&
                        distance > .45f && distance < 1.65f, "crouched movement overrides sprint and reduces capsule height");
                    Next();
                }
                else if (stage == 8 && elapsed > .38)
                {
                    Require(Mathf.Abs(rowan.GetComponent<CharacterController>().height - standingHeight) < .01f,
                        "standing restores capsule height");
                    Debug.Log($"Juniper smoke passed. Jump apex {peak:F2}. Climb peak {climbPeak:F2}.");
                    Finish(0);
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Finish(1);
            }
        }

        private static void Next()
        {
            start = rowan.transform.position;
            started = EditorApplication.timeSinceStartup;
            stage++;
        }

        private static void CheckGrip()
        {
            int hands = 0;
            float minimum = 10f;
            float reach = 0f;
            foreach (var mitten in GameObject.Find("Rowan / physics bodies").GetComponentsInChildren<MeshRenderer>())
            {
                if (!mitten.name.Contains("mitten")) continue;
                hands++;
                Vector3 offset = mitten.bounds.center - rowan.transform.position;
                minimum = Mathf.Min(minimum, Vector3.Dot(offset, rowan.transform.forward));
                reach = Mathf.Max(reach, Vector3.Distance(mitten.bounds.center, rowan.transform.position + Vector3.up * .82f));
            }
            if (hands != 2) throw new Exception($"Expected two hand meshes, found {hands}");
            if (reach < .78f)
            {
                closestHands = Mathf.Max(closestHands, minimum);
                forwardGrip |= minimum > .10f;
            }
        }

        private static void Capture(string filename = "Juniper Trail - Gameplay.png")
        {
            var camera = Camera.main;
            var target = RenderTexture.GetTemporary(1120, 700, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            var pixels = new Texture2D(1120, 700, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1120, 700), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.GetFullPath("../" + filename), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }

        private static void Require(bool condition, string label)
        {
            if (!condition) throw new Exception("Juniper smoke failed: " + label);
            Debug.Log("Juniper smoke verified: " + label);
        }

        private static void Finish(int exitCode)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(exitCode);
        }
    }
}
