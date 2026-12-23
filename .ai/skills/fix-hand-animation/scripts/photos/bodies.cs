            // Every soldier from head to foot in ten poses: a row each. FIRST=4 LAST=10 for some only.
            int first = int.Parse(System.Environment.GetEnvironmentVariable("FIRST") ?? "0");
            int last = int.Parse(System.Environment.GetEnvironmentVariable("LAST") ?? (roster.Count - 1).ToString());
            var line = new List<MeleeCombatant>();
            for (int i = first; i <= last; i++) line.Add(Stand(prefab, roster, i, player.transform.position + new Vector3(6f * (i - first), 0f, 60f)));
            yield return Frames(5);
            var sheet = new Sheet(10, line.Count, 330, 400);
            void Shoot(int column, float yaw)
            {
                for (int r = 0; r < line.Count; r++)
                {
                    Aim(side, line[r].transform, line[r].transform.position + Vector3.up * 1.05f, yaw, 0.1f, 3.2f, 42f);
                    sheet.Take(side, column, r);
                }
            }

            line.ForEach(f => { f.SetShield(A<ShieldDefinition>("S_Shield")); f.Equip(A<WeaponDefinition>("W_ArmingSword")); });
            yield return Frames(50);
            Shoot(0, 15f);
            Shoot(1, 100f);
            line.ForEach(f => f.TryStartAttack(SwingDirection.Up));
            yield return Until(line[0], 0.8f);
            Shoot(2, 40f);
            yield return Until(line[0], 1.6f);
            Shoot(3, 40f);
            yield return Until(line[0], 9f);
            yield return Frames(20);
            line.ForEach(f => f.TryStartThrust());
            yield return Until(line[0], 1.8f);
            Shoot(4, 60f);
            yield return Until(line[0], 9f);
            yield return Frames(20);
            line.ForEach(f => f.TryStartBlock());
            yield return Frames(25);
            Shoot(5, 25f);
            line.ForEach(f => { f.EndBlock(); f.SetShield(null); f.Equip(A<WeaponDefinition>("W_GreatAxe")); });
            yield return Frames(60);
            Shoot(6, -30f);
            line.ForEach(f => f.TryStartAttack(SwingDirection.Right));
            yield return Until(line[0], 0.8f);
            Shoot(7, 20f);
            yield return Until(line[0], 9f);
            line.ForEach(f => f.Equip(A<WeaponDefinition>("W_Spear_TwoHand")));
            yield return Frames(50);
            line.ForEach(f => f.TryStartAttack(SwingDirection.UpRight));
            yield return Until(line[0], 0.55f);
            Shoot(8, 25f);
            yield return Until(line[0], 9f);
            line.ForEach(f => f.Equip(A<WeaponDefinition>("W_Bow")));
            yield return Frames(50);
            line.ForEach(f => f.TryStartDraw());
            yield return Frames(70);
            Shoot(9, -60f);
            sheet.Save("bodies");
