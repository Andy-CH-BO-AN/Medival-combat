            // Each soldier standing and running with each weapon: pictures of one, and how deep weapon and forearms go into everybody.
            // LOOK=0 pictured; LOOKS=0,3 measured (default all); WEAPONS=...; SPEEDS=0,1.6,4.5
            string env(string n, string d) => System.Environment.GetEnvironmentVariable(n) is string s && s.Length > 0 ? s : d;
            int pictured = int.Parse(env("LOOK", "0"));
            string[] weapons = env("WEAPONS", "W_ArmingSword,W_HandAxe,W_Spear_OneHand,W_Spear_TwoHand,W_Partisan,W_BannerLance,W_GreatAxe,W_Longsword,W_Fists,W_Bow").Split(',');
            float[] speeds = env("SPEEDS", "0,4.5").Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var looks = env("LOOKS", string.Join(",", Enumerable.Range(0, roster.Count))).Split(',').Select(int.Parse).ToList();
            var line = looks.ConvertAll(l => Stand(prefab, roster, l, player.transform.position + new Vector3(3f * looks.IndexOf(l), 0f, 60f)));
            yield return Frames(5);
            var baked = new Mesh();
            // Solid angle of the body (without arms) seen from a point: more than half of the sphere is inside.
            float Winding(Vector3 p, Vector3[] v, int[] t)
            {
                double sum = 0;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]] - p, b = v[t[i + 1]] - p, c = v[t[i + 2]] - p;
                    float la = a.magnitude, lb = b.magnitude, lc = c.magnitude;
                    sum += 2.0 * System.Math.Atan2(Vector3.Dot(a, Vector3.Cross(b, c)), la * lb * lc + Vector3.Dot(a, b) * lc + Vector3.Dot(b, c) * la + Vector3.Dot(c, a) * lb);
                }
                return (float)(System.Math.Abs(sum) / (4 * System.Math.PI));
            }
            var tris = new Dictionary<MeleeCombatant, List<(SkinnedMeshRenderer, int[])>>();
            foreach (var f in line)
            {
                Animator an = f.GetComponent<SoldierBody>().Animator;
                var list = new List<(SkinnedMeshRenderer, int[])>();
                foreach (var s in an.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var arms = s.bones.Select(b => b != null && (b.IsChildOf(an.GetBoneTransform(HumanBodyBones.LeftUpperArm)) || b.IsChildOf(an.GetBoneTransform(HumanBodyBones.RightUpperArm)))).ToArray();
                    var w = s.sharedMesh.boneWeights;
                    bool Arm(int i) => (arms[w[i].boneIndex0] ? w[i].weight0 : 0) + (arms[w[i].boneIndex1] ? w[i].weight1 : 0) + (arms[w[i].boneIndex2] ? w[i].weight2 : 0) > 0.5f;
                    var t = s.sharedMesh.triangles; var keep = new List<int>();
                    for (int i = 0; i < t.Length; i += 3) if (!Arm(t[i]) && !Arm(t[i + 1]) && !Arm(t[i + 2])) { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                    list.Add((s, keep.ToArray()));
                }
                tris[f] = list;
            }
            // Deepest (m) of the points within the body.
            float Deep(MeleeCombatant f, List<Vector3> points, out Vector3 where)
            {
                var deep = new float[points.Count];
                foreach (var (s, t) in tris[f])
                {
                    s.BakeMesh(baked, true);
                    Matrix4x4 m = s.transform.localToWorldMatrix;
                    Vector3[] v = baked.vertices.Select(x => m.MultiplyPoint3x4(x)).ToArray();
                    System.Threading.Tasks.Parallel.For(0, points.Count, i =>
                    {
                        if (Winding(points[i], v, t) < 0.5f) return;
                        float near = 9f;
                        for (int k = 0; k < t.Length; k++) near = Mathf.Min(near, (v[t[k]] - points[i]).sqrMagnitude);
                        deep[i] = Mathf.Max(deep[i], Mathf.Sqrt(near));
                    });
                }
                float most = deep.Max();
                where = f.transform.InverseTransformPoint(points[System.Array.IndexOf(deep, most)]);
                return most;
            }
            const int Phases = 5;
            foreach (float speed in speeds)
            {
                var sheet = new Sheet(6, weapons.Length, 380, 420);
                for (int wi = 0; wi < weapons.Length; wi++)
                {
                    line.ForEach(f => { f.SetShield(null); f.Equip(A<WeaponDefinition>(weapons[wi])); f.GetComponent<Mannequin>().TreadmillVelocity = new Vector3(0, 0, speed); });
                    yield return Frames(70);
                    var worst = line.ConvertAll(_ => (d: 0f, at: Vector3.zero, ar: 0f, al: 0f, hand: 0f));
                    for (int phase = 0; phase < Phases; phase++)
                    {
                        yield return Frames(8);
                        for (int i = 0; i < line.Count; i++)
                        {
                            var f = line[i]; var body = f.GetComponent<SoldierBody>();
                            var o = worst[i];
                            if (weapons[wi] != "W_Fists")
                            {
                                var pts = new List<Vector3>();
                                for (int k = 0; k <= 24; k++) pts.Add(f.WeaponRig.TransformPoint(0, 0, Mathf.Lerp(f.WeaponExtent.x, f.WeaponExtent.y, k / 24f)));
                                float d = Deep(f, pts, out Vector3 at);
                                if (d > o.d) { o.d = d; o.at = at; }
                                o.hand = Mathf.Max(o.hand, Mathf.Max(weapons[wi] == "W_Bow" ? 0 : Vector3.Distance(body.RightGripPoint, f.WeaponRig.TransformPoint(0, 0, f.Weapon.RightHandOnSupportGrip ? f.Weapon.SupportGrip : 0)),
                                    f.Weapon.IsTwoHanded && !f.Weapon.IsBow ? Vector3.Distance(body.LeftGripPoint, f.WeaponRig.TransformPoint(0, 0, f.Weapon.RightHandOnSupportGrip ? 0 : f.Weapon.SupportGrip)) : 0));
                            }
                            for (int side_ = 0; side_ < 2; side_++)
                            {
                                Vector3 e = body.Bone(side_ == 0 ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm).position, h = body.Bone(side_ == 0 ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand).position;
                                var pts = new List<Vector3>(); for (int k = 0; k <= 6; k++) pts.Add(Vector3.Lerp(e, h, k / 6f));
                                float d = Deep(f, pts, out _);
                                if (side_ == 0) o.ar = Mathf.Max(o.ar, d); else o.al = Mathf.Max(o.al, d);
                            }
                            worst[i] = o;
                        }
                        int p = looks.IndexOf(pictured);
                        if (p >= 0 && phase < 3)
                        {
                            Vector3 mid = line[p].transform.position + Vector3.up * 1.0f;
                            Aim(side, line[p].transform, mid, 25f, 0.15f, 3f, 42f); sheet.Take(side, phase * 2, wi);
                            Aim(side, line[p].transform, mid, phase == 1 ? -75f : 80f, 0.15f, 3f, 42f); sheet.Take(side, phase * 2 + 1, wi);
                        }
                    }
                    Debug.Log($"ZZ v={speed} {weapons[wi]} weapon-in-body cm: " + string.Join(" ", worst.Select((o, i) => $"{looks[i]}:{o.d * 100:F0}")) + $" | forearms R " + string.Join(" ", worst.Select(o => $"{o.ar * 100:F0}")) + " L " + string.Join(" ", worst.Select(o => $"{o.al * 100:F0}")) + $" | off grip {worst.Max(o => o.hand) * 100:F0} | look0 at {worst[0].at}");
                }
                sheet.Save("v" + speed);
            }
