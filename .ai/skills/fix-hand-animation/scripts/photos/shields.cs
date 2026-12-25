            // The shield held up high and over the head: every soldier a row, one sheet per shield.
            // SHIELDS=S_Shield,S_EagleShield LOOKS=0,11 WEAPON=W_ArmingSword for some only.
            string shields = System.Environment.GetEnvironmentVariable("SHIELDS") ?? "S_Shield,S_BerserkerShield,S_DragonShield,S_EagleShield,S_LaurelShield,S_PaladinShield";
            string looks = System.Environment.GetEnvironmentVariable("LOOKS") ?? string.Join(",", Enumerable.Range(0, roster.Count));
            string arm = System.Environment.GetEnvironmentVariable("WEAPON") ?? "W_ArmingSword";
            var line = new List<MeleeCombatant>();
            foreach (string look in looks.Split(',')) line.Add(Stand(prefab, roster, int.Parse(look), player.transform.position + new Vector3(6f * line.Count, 0f, 60f)));
            yield return Frames(5);
            foreach (string shield in shields.Split(','))
            {
                line.ForEach(f => { f.HoldShieldUp(ShieldHold.AtHisSide); f.SetShield(A<ShieldDefinition>(shield)); f.Equip(A<WeaponDefinition>(arm)); });
                yield return Frames(50);
                ShieldBack back = ShieldBack.Of(line[0].ShieldModel);
                Debug.Log($"ZZ {shield} left {back.Left:0.00} right {back.Right:0.00} bottom {back.Bottom:0.00} top {back.Top:0.00}");
                var sheet = new Sheet(11, line.Count, 300, 360);
                int column = 0;
                void Body(float yaw, float height)
                {
                    for (int r = 0; r < line.Count; r++)
                    {
                        Aim(side, line[r].transform, line[r].transform.position + Vector3.up * 1.2f, yaw, height, 3f, 40f);
                        sheet.Take(side, column, r);
                    }

                    column++;
                }

                void Hand(HumanBodyBones bone, float yaw, float height)
                {
                    for (int r = 0; r < line.Count; r++)
                    {
                        Transform hand = line[r].GetComponentsInChildren<Animator>().First(a => a.isHuman).GetBoneTransform(bone);
                        Aim(side, line[r].transform, hand.position, yaw, height, 0.42f, 60f);
                        sheet.Take(side, column, r);
                    }

                    column++;
                }

                line.ForEach(f => f.HoldShieldUp(ShieldHold.High));
                yield return Frames(40);
                Body(20f, 0.1f);
                Body(-90f, 0.1f);
                Hand(HumanBodyBones.LeftHand, 170f, 1.6f); // over his shoulder
                Hand(HumanBodyBones.LeftHand, -110f, 0.1f);
                line.ForEach(f => f.HoldShieldUp(ShieldHold.Overhead));
                yield return Frames(11);
                Body(-60f, 0.1f); // on its way up
                yield return Frames(40);
                Body(20f, -0.05f);
                Body(-90f, 0.1f);
                Hand(HumanBodyBones.LeftHand, 40f, -0.4f);
                Hand(HumanBodyBones.RightHand, 40f, 0.3f);
                line.ForEach(f => f.GetComponent<Mannequin>().TreadmillVelocity = new Vector3(0f, 0f, 1.6f));
                yield return Frames(70);
                Body(60f, 0.1f);
                line.ForEach(f => { f.GetComponent<Mannequin>().TreadmillVelocity = null; f.TryStartThrust(); });
                yield return Until(line[0], 1.8f);
                Body(50f, 0.1f);
                yield return Until(line[0], 9f);
                sheet.Save(shield);
            }
