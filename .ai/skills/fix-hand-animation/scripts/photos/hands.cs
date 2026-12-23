            // Both hands of every soldier, close up from two sides: a row per weapon, hand and side.
            // LOOKS=0,4,5 for some soldiers only; WEAPONS=W_GreatAxe,... for other weapons.
            string chosen = System.Environment.GetEnvironmentVariable("LOOKS");
            var looks = new List<int>();
            for (int i = 0; i < roster.Count; i++)
            {
                if (string.IsNullOrEmpty(chosen) || System.Array.IndexOf(chosen.Split(','), i.ToString()) >= 0) looks.Add(i);
            }

            string[] weapons = (System.Environment.GetEnvironmentVariable("WEAPONS") ?? "W_ArmingSword,W_GreatAxe,W_Fists").Split(',');
            List<MeleeCombatant> line = looks.ConvertAll(l => Stand(prefab, roster, l, player.transform.position + new Vector3(2.5f * looks.IndexOf(l), 0f, 60f)));
            yield return Frames(5);
            int half = (looks.Count + 1) / 2; // two sheets, to stay readable
            var sheets = new[] { new Sheet(half, weapons.Length * 4, 320, 320), new Sheet(half, weapons.Length * 4, 320, 320) };
            for (int w = 0; w < weapons.Length; w++)
            {
                line.ForEach(f => f.Equip(A<WeaponDefinition>(weapons[w])));
                if (weapons[w] == "W_Fists") line.ForEach(f => f.TryStartBlock());
                yield return Frames(50);
                for (int i = 0; i < line.Count; i++)
                {
                    var body = line[i].GetComponent<SoldierBody>();
                    for (int shot = 0; shot < 4; shot++)
                    {
                        bool right = shot < 2;
                        Vector3 at = body.Bone(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal).position;
                        float yaw = shot % 2 == 0 ? -45f : 65f; // the fingers' side, then the back of the hand
                        Aim(side, line[i].transform, at, right ? yaw : -yaw, 0.3f, 0.55f, 26f);
                        sheets[i / half].Take(side, i % half, w * 4 + shot);
                    }
                }

                line.ForEach(f => f.EndBlock());
                yield return Frames(10);
            }

            sheets[0].Save("hands1");
            sheets[1].Save("hands2");
