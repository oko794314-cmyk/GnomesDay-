using UnityEngine;

namespace GnomesDay
{
    [DefaultExecutionOrder(-40)]
    public sealed class TrailCargo : MonoBehaviour
    {
        private readonly ForageItem[] slots = new ForageItem[4];
        private readonly float[] seating = new float[4];
        private RowanTraversal rowan;
        private ForageItem hands, near;
        private Camera view;
        private readonly RaycastHit[] handHits = new RaycastHit[12];
        private Collider[] avatarColliders;
        private GUIStyle hint;
        public bool InventoryOpen { get; private set; }
        public bool OwnsInteract { get; private set; }
        public bool HandsFull => hands;
        public int SlotCount => slots.Length;
        public int SelectedSlot { get; private set; } = -1;
        public bool HasPickupTarget => near && !hands;
        public Vector3 GripPoint => hands ? hands.transform.TransformPoint(Vector3.up * hands.gripHeight) : transform.position;
        public static bool InteractHeld => Input.GetKey(KeyCode.E);
        // Another system (RowanInteractor) used this E press: no climbing until E is released.
        public void ClaimInteract() => OwnsInteract = true;
        public ForageItem ItemAt(int slot) => slots[slot];
        public ForageItem Held => hands;
        // The held item was used up (a rope pegged at a ledge): it leaves the hands and the world.
        public void ConsumeHeld()
        {
            if (!hands) return;
            var item = hands;
            hands = null;
            item.Owner = null;
            Destroy(item.gameObject);
        }
        // Test hook (co-op check): take a given item into the hands as if picked up.
        public bool TakeForTest(ForageItem item)
        {
            if (hands || !item || item.Owner) return false;
            hands = item; item.Owner = this; SetIgnorePlayer(item, true);
            item.Body.position = HandPoint();
            return true;
        }
        public int Count
        {
            get
            {
                int count = 0;
                foreach (ForageItem item in slots) if (item) count++;
                return count;
            }
        }

        [System.Serializable]
        public sealed class ItemSave
        {
            public string id;
            public int slot;
            public Vector3 position;
            public Quaternion rotation;
        }

        [System.Serializable]
        public sealed class SaveData { public ItemSave[] items; }

        public SaveData CaptureSave()
        {
            ForageItem[] all = FindObjectsByType<ForageItem>(FindObjectsSortMode.None);
            var data = new SaveData { items = new ItemSave[all.Length] };
            for (int i = 0; i < all.Length; i++)
            {
                var item = all[i];
                data.items[i] = new ItemSave { id = item.name, slot = item == hands ? -2 : System.Array.IndexOf(slots, item),
                    position = item.transform.position, rotation = item.transform.rotation };
            }
            return data;
        }

        public void RestoreSave(SaveData data)
        {
            if (data?.items == null) return;
            ForageItem held = null;
            foreach (ForageItem item in FindObjectsByType<ForageItem>(FindObjectsSortMode.None))
            {
                ItemSave entry = System.Array.Find(data.items, saved => saved.id == item.name);
                if (entry == null) { Destroy(item.gameObject); continue; }
                if (entry.slot == -2) { held = item; continue; }
                if (entry.slot >= 0 && entry.slot < slots.Length)
                {
                    hands = item; item.Owner = this; Stow(entry.slot);
                }
                else
                {
                    item.Body.position = entry.position;
                    item.Body.rotation = entry.rotation;
                }
            }
            if (!held) return;
            hands = held;
            held.Owner = this;
            SetIgnorePlayer(held, true);
            held.Body.position = transform.position + transform.forward * .58f + Vector3.up * .45f;
        }
        public float CarriedMass
        {
            get
            {
                float total = hands ? hands.Body.mass : 0f;
                foreach (ForageItem item in slots) if (item) total += item.Body.mass;
                return total;
            }
        }

        private void Start()
        {
            rowan = GetComponent<RowanTraversal>();
            view = Camera.main;
            avatarColliders = GetComponentsInChildren<Collider>();
        }

        private void Update()
        {
            if (!InteractHeld) OwnsInteract = false;
            if (!rowan || !view || TrailFrontEnd.BlocksGameplay) return;
            if (rowan.IsTumbling)
            {
                if (hands) Drop();
                InventoryOpen = false;
                near = null;
                return;
            }
            if (Input.GetKeyDown(KeyCode.Tab) && !rowan.IsClimbing) InventoryOpen = !InventoryOpen;
            if (InventoryOpen && Input.GetKeyDown(KeyCode.Escape)) InventoryOpen = false;
            if (rowan.IsRecovering || InventoryOpen) return;
            near = hands || rowan.IsClimbing ? null : FindItem();
            bool interact = Input.GetKeyDown(KeyCode.E) || Input.inputString.Contains("у") || Input.inputString.Contains("У");
            if (interact && hands) { OwnsInteract = true; Drop(); }
            else if (interact && near) TryPickupAtLook();
            if (Input.GetKeyDown(KeyCode.F) && !rowan.IsClimbing) TogglePack();
        }

        public bool TryPickupAtLook()
        {
            if (!view || hands || rowan.IsClimbing || rowan.IsTumbling) return false;
            ForageItem item = FindItem();
            if (!item) return false;
            hands = item;
            item.Owner = this;
            SetIgnorePlayer(item, true);
            OwnsInteract = true;
            near = null;
            return true;
        }

        public void TogglePack()
        {
            if (hands)
            {
                int slot = System.Array.FindIndex(slots, item => !item);
                if (slot >= 0) Stow(slot);
            }
            else
            {
                int slot = System.Array.FindIndex(slots, item => item);
                if (slot >= 0) Retrieve(slot);
            }
        }

        public void Stow(int slot)
        {
            if (!hands || slots[slot] || !rowan.PackSkin) return;
            ForageItem item = hands;
            slots[slot] = item;
            SelectedSlot = slot;
            seating[slot] = .24f;
            hands = null;
            Rigidbody body = item.Body;
            body.linearVelocity = body.angularVelocity = Vector3.zero;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.detectCollisions = false;
            item.transform.SetParent(rowan.PackSkin, false);
            SeatItem(item, slot);
        }

        public void Retrieve(int slot)
        {
            if (hands || !slots[slot]) return;
            hands = slots[slot];
            slots[slot] = null;
            SelectedSlot = -1;
            hands.SetPackClip(new Vector4(0, 0, 0, 1));
            hands.transform.SetParent(null, true);
            hands.transform.SetPositionAndRotation(HandPoint(), Quaternion.Euler(0, view.transform.eulerAngles.y, 0));
            var body = hands.Body;
            body.position = hands.transform.position;
            body.rotation = hands.transform.rotation;
            body.isKinematic = false;
            body.detectCollisions = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            SetIgnorePlayer(hands, true);
        }

        private void SeatItem(ForageItem item, int slot)
        {
            // Stage the contents by silhouette. The tall cap sits high, the cup stays tucked in.
            float x = item.kind == ForageItem.Kind.Amanita ? 0 : item.kind == ForageItem.Kind.Chanterelle ? -.146f : .152f;
            float y = (item.kind == ForageItem.Kind.Cup ? .045f : item.kind == ForageItem.Kind.Chanterelle ? -.07f : -.22f) + seating[slot];
            // PackSkin faces out of Rowan's back.  A shallow negative depth keeps contents inside the mouth,
            // instead of hanging from a separate invisible point behind the rucksack.
            float z = item.kind == ForageItem.Kind.Amanita ? -.055f : -.025f;
            var local = new Vector3(x, y, z);
            var rotation = Quaternion.Euler(item.kind == ForageItem.Kind.Amanita ? -15 : -7,
                7, x < 0 ? 13 : x > 0 ? -14 : -4);
            item.transform.SetLocalPositionAndRotation(local, rotation);
            item.Body.position = rowan.PackSkin.TransformPoint(local);
            item.Body.rotation = rowan.PackSkin.rotation * rotation;
            Vector3 normal = rowan.PackSkin.up;
            Vector3 rim = rowan.PackSkin.TransformPoint(new Vector3(0, .156f, -.062f));
            item.SetPackClip(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(normal, rim)));
        }

        private void LateUpdate()
        {
            if (!rowan || !rowan.PackSkin) return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i]) continue;
                seating[i] = Mathf.MoveTowards(seating[i], 0, Time.deltaTime * .90f);
                SeatItem(slots[i], i);
            }
        }

        public bool MoveSlot(int from, int to)
        {
            if (from == to || !slots[from]) return false;
            (slots[to], slots[from]) = (slots[from], slots[to]);
            (seating[to], seating[from]) = (seating[from], seating[to]);
            SelectedSlot = to;
            return true;
        }

        public void CloseInventory() => InventoryOpen = false;
        public void DemoOpenInventory() => InventoryOpen = true;

        public void ClickSlot(int slot, int button, int clicks)
        {
            if (button == 1 && slots[slot] && slots[slot].kind == ForageItem.Kind.Chanterelle)
            {
                rowan.Eat(.34f);
                Destroy(slots[slot].gameObject);
                slots[slot] = null;
                if (SelectedSlot == slot) SelectedSlot = -1;
            }
            else if (button != 0) return;
            else if (hands && !slots[slot]) Stow(slot);
            else if (clicks >= 2 && slots[slot]) Retrieve(slot);
            else if (SelectedSlot >= 0 && SelectedSlot != slot && slots[SelectedSlot]) MoveSlot(SelectedSlot, slot);
            else SelectedSlot = slots[slot] ? slot : -1;
        }

        public void Drop()
        {
            if (!hands) return;
            hands.Owner = null;
            SetIgnorePlayer(hands, false);
            hands.Body.AddForce(transform.forward * .5f, ForceMode.VelocityChange);
            hands = null;
        }

        private void SetIgnorePlayer(ForageItem item, bool ignore)
        {
            foreach (Collider collider in item.GetComponentsInChildren<Collider>())
            {
                foreach (Collider player in avatarColliders) Physics.IgnoreCollision(collider, player, ignore);
                rowan.SetItemCollision(collider, ignore);
            }
        }

        private ForageItem FindItem()
        {
            Ray ray = new Ray(view.transform.position, view.transform.forward);
            if (!Physics.SphereCast(ray, .14f, out RaycastHit hit, 2.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return null;
            var item = hit.collider.GetComponentInParent<ForageItem>();
            return item && !item.Owner ? item : null;
        }

        private Vector3 HandPoint()
        {
            TrailCamera trailCamera = view.GetComponent<TrailCamera>();
            Vector3 desired = trailCamera ? trailCamera.HeldItemPoint() : view.transform.TransformPoint(new Vector3(.21f, -.26f, .76f));
            Vector3 origin = view.transform.position;
            // In third person the grip lives on Rowan, not at the camera behind him.
            if (trailCamera && !trailCamera.IsFirstPerson) origin = transform.position + Vector3.up * .52f;
            Vector3 direction = desired - origin;
            float distance = direction.magnitude;
            int count = Physics.SphereCastNonAlloc(origin, .12f, direction.normalized, handHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = handHits[i];
                if (hit.collider.transform.IsChildOf(transform) || (hands && hit.rigidbody == hands.Body))
                    continue;
                distance = Mathf.Min(distance, Mathf.Max(0, hit.distance - .04f));
            }
            return origin + direction.normalized * distance;
        }

        private void FixedUpdate()
        {
            if (!hands || !view) return;
            Rigidbody body = hands.Body;
            Vector3 goal = HandPoint();
            // A bounded spring keeps the object tactile but prevents the explosive "flying mushroom" failure.
            body.AddForce(Vector3.ClampMagnitude((goal - body.position) * 104f - body.linearVelocity * 23f, 52f) -
                Physics.gravity, ForceMode.Acceleration);
            Quaternion goalRotation = Quaternion.Euler(hands.kind == ForageItem.Kind.Amanita ? 24 : 7, view.transform.eulerAngles.y, 5);
            Quaternion error = goalRotation * Quaternion.Inverse(body.rotation);
            error.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180) angle -= 360;
            body.AddTorque(axis * (angle * Mathf.Deg2Rad * 58f) - body.angularVelocity * 11f, ForceMode.Acceleration);
            if ((body.position - goal).sqrMagnitude > 2.25f)
            {
                body.position = goal;
                body.rotation = goalRotation;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        private void OnGUI()
        {
            if (!rowan || !view || TrailFrontEnd.BlocksGameplay || GameUI.Active) return;
            hint ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold };
            if (InventoryOpen)
            {
                Rect bag = RowanVitals.BagRect(Screen.width, Screen.height);
                Event input = Event.current;
                if (input.type != EventType.MouseDown) return;
                if (RowanVitals.BagClose(bag).Contains(input.mousePosition))
                {
                    InventoryOpen = false;
                    input.Use();
                    return;
                }
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!RowanVitals.BagSlot(bag, i).Contains(input.mousePosition)) continue;
                    ClickSlot(i, input.button, input.clickCount);
                    input.Use();
                    return;
                }
                return;
            }
            string message = hands ? (Count < slots.Length ? "F  У рюкзак    ·    E  Відпустити" : "Рюкзак повний    ·    E  Відпустити") : null;
            if (message != null) GUI.Label(new Rect(Screen.width / 2f - 225, Screen.height * .73f, 450, 32), message, hint);
        }
    }
}
