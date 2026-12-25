            // Nine men shoulder to shoulder on the march, the front three with their shields high and the others over their
            // heads, and what the player sees under his own. SHIELD=S_LaurelShield WEAPON=W_Spear_OneHand for others.
            string shield = System.Environment.GetEnvironmentVariable("SHIELD") ?? "S_Shield", arm = System.Environment.GetEnvironmentVariable("WEAPON") ?? "W_ArmingSword";
            var men = new List<MeleeCombatant>();
            Vector3 middle = player.transform.position + new Vector3(0f, 0f, 60f);
            for (int i = 0; i < 9; i++) men.Add(Stand(prefab, roster, i % 9, middle + new Vector3((i % 3 - 1) * 0.65f, 0f, i / 3 * 0.75f)));
            yield return Frames(5);
            men.ForEach(f => { f.SetShield(A<ShieldDefinition>(shield)); f.Equip(A<WeaponDefinition>(arm)); });
            yield return Frames(40);
            men.ForEach(f => { f.HoldShieldUp(men.IndexOf(f) < 3 ? ShieldHold.High : ShieldHold.Overhead); f.GetComponent<Mannequin>().TreadmillVelocity = new Vector3(0f, 0f, 1.6f); });
            var sheet = new Sheet(4, 4, 640, 480);
            for (int row = 0; row < 3; row++)
            {
                yield return Frames(row == 0 ? 60 : 17);
                int column = 0;
                foreach ((float yaw, float height, float far) in new[] { (15f, 0.2f, 3.4f), (90f, 0.1f, 3.4f), (-60f, 0.6f, 3.4f), (170f, 0.35f, 3.4f) })
                {
                    Aim(side, men[0].transform, middle + new Vector3(0f, 1.2f, 0.75f), yaw, height, far, 42f);
                    sheet.Take(side, column++, row);
                }
            }

            men.ForEach(f => f.gameObject.SetActive(false));
            player.SetShield(A<ShieldDefinition>(shield));
            player.Equip(A<WeaponDefinition>(arm));
            yield return Frames(40);
            for (int shot = 0; shot < 4; shot++)
            {
                if (shot == 1) player.HoldShieldUp(ShieldHold.Overhead);
                if (shot == 3) player.TryStartThrust();
                yield return shot == 3 ? Until(player, 1.8f) : Frames(shot == 1 ? 9 : 40);
                sheet.Take(cam, shot, 3);
            }

            sheet.Save("ranks_" + shield + "_" + arm);
