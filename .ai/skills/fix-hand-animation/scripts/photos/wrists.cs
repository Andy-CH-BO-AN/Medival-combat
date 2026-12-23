            // Measures every soldier through all eight swings, twice: the most either wrist bends and
            // how far the right elbow rises above both its shoulder and its hand. Then the bow hand's
            // distance from the bow while drawing. Only what is out of bounds is printed, and a summary.
            // LOOKS=0,4 for some soldiers only; WEAPON=W_GreatAxe for another weapon.
            string chosen = System.Environment.GetEnvironmentVariable("LOOKS");
            var looks = new List<int>();
            for (int i = 0; i < roster.Count; i++)
            {
                if (string.IsNullOrEmpty(chosen) || System.Array.IndexOf(chosen.Split(','), i.ToString()) >= 0) looks.Add(i);
            }

            const float WristLimit = 80f, ElbowLimit = 0.12f, BowLimit = 0.02f;
            string weapon = System.Environment.GetEnvironmentVariable("WEAPON") ?? "W_Spear_TwoHand";
            List<MeleeCombatant> line = looks.ConvertAll(l => Stand(prefab, roster, l, player.transform.position + new Vector3(4f * looks.IndexOf(l), 0f, 60f)));
            line.ForEach(f => f.Equip(A<WeaponDefinition>(weapon)));
            yield return Frames(40);

            float Bend(SoldierBody b, bool right)
            {
                Vector3 elbow = b.Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm).position;
                Vector3 wrist = b.Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand).position;
                Vector3 knuckle = b.Bone(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal).position;
                return Vector3.Angle(wrist - elbow, knuckle - wrist);
            }

            float worstWrist = 0f, worstElbow = 0f, worstBow = 0f;
            for (int round = 0; round < 2; round++) // the second swing starts from where the first one ended
            {
                for (int d = 0; d < 8; d++)
                {
                    var wrists = new float[line.Count];
                    var when = new float[line.Count];
                    var elbows = new float[line.Count];
                    line.ForEach(f => f.TryStartAttack((SwingDirection)d));
                    while (line.Exists(f => f.IsAttacking))
                    {
                        yield return null;
                        for (int i = 0; i < line.Count; i++)
                        {
                            var b = line[i].GetComponent<SoldierBody>();
                            float bend = Mathf.Max(Bend(b, true), Bend(b, false));
                            if (bend > wrists[i]) (wrists[i], when[i]) = (bend, line[i].AttackProgress);
                            float beside = Mathf.Max(b.Bone(HumanBodyBones.RightUpperArm).position.y, b.Bone(HumanBodyBones.RightHand).position.y);
                            elbows[i] = Mathf.Max(elbows[i], b.Bone(HumanBodyBones.RightLowerArm).position.y - beside);
                        }
                    }

                    for (int i = 0; i < line.Count; i++)
                    {
                        worstWrist = Mathf.Max(worstWrist, wrists[i]);
                        worstElbow = Mathf.Max(worstElbow, elbows[i]);
                        if (wrists[i] > WristLimit || elbows[i] > ElbowLimit)
                        {
                            Debug.Log($"ZZ {roster.Name(looks[i])} ({looks[i]}) {(SwingDirection)d} round {round}: wrist {wrists[i]:F0} deg at {when[i]:F2}, elbow up {elbows[i]:F2} m");
                        }
                    }

                    yield return Frames(30);
                }
            }

            line.ForEach(f => f.Equip(A<WeaponDefinition>("W_Bow")));
            yield return Frames(50);
            line.ForEach(f => f.TryStartDraw());
            var off = new float[line.Count];
            for (int k = 0; k < 120; k++)
            {
                yield return null;
                if (k == 100) line.ForEach(f => f.ReleaseShot());
                for (int i = 0; i < line.Count; i++)
                {
                    off[i] = Mathf.Max(off[i], Vector3.Distance(line[i].GetComponent<SoldierBody>().LeftGripPoint, line[i].WeaponRig.position));
                }
            }

            for (int i = 0; i < line.Count; i++)
            {
                worstBow = Mathf.Max(worstBow, off[i]);
                if (off[i] > BowLimit) Debug.Log($"ZZ {roster.Name(looks[i])} ({looks[i]}): bow hand {off[i]:F3} m off the bow");
            }

            Debug.Log($"ZZ {line.Count} soldiers, {weapon}: wrist at most {worstWrist:F0} deg, elbow up at most {worstElbow:F2} m, bow hand at most {worstBow:F3} m off");
