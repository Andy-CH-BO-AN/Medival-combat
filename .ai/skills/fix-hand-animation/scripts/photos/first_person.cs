            // What the player sees as each soldier: a row each. LOOKS=0,4,5 for some only.
            string chosen = System.Environment.GetEnvironmentVariable("LOOKS");
            var looks = new List<int>();
            for (int i = 0; i < roster.Count; i++)
            {
                if (string.IsNullOrEmpty(chosen) || System.Array.IndexOf(chosen.Split(','), i.ToString()) >= 0) looks.Add(i);
            }

            var sheet = new Sheet(8, looks.Count, 480, 300);
            for (int row = 0; row < looks.Count; row++)
            {
                DuelSettings.PlayerLook = looks[row]; // dressed as the scene loads
                yield return SceneManager.UnloadSceneAsync("M0_Arena");
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Additive));
                yield return Frames(10);
                input = Object.FindAnyObjectByType<PlayerCombatInput>();
                input.enabled = false;
                input.GetComponent<MedievalCombat.Characters.PlayerInputReader>().enabled = false;
                player = input.GetComponent<MeleeCombatant>();
                player.SwayScale = 0f;
                cam = Camera.main;
                foreach (var other in Object.FindObjectsByType<MeleeCombatant>()) other.gameObject.SetActive(other == player);
                var motor = player.GetComponent<MedievalCombat.Characters.FirstPersonMotor>();

                player.SetShield(null);
                player.Equip(A<WeaponDefinition>("W_ArmingSword"));
                yield return Frames(45);
                sheet.Take(cam, 0, row);
                player.TryStartAttack(SwingDirection.Right);
                yield return Until(player, 0.9f);
                sheet.Take(cam, 1, row);
                yield return Until(player, 2.1f);
                sheet.Take(cam, 2, row);
                yield return Until(player, 9f);
                yield return Frames(15);
                player.TryStartThrust();
                yield return Until(player, 1.9f);
                sheet.Take(cam, 3, row);
                yield return Until(player, 9f);
                yield return Frames(15);
                motor.AddLook(new Vector2(0f, -65f)); // down at the body
                yield return Frames(20);
                sheet.Take(cam, 4, row);
                motor.AddLook(new Vector2(0f, 65f));
                player.Equip(A<WeaponDefinition>("W_GreatAxe"));
                yield return Frames(50);
                sheet.Take(cam, 5, row);
                player.TryStartAttack(SwingDirection.Right);
                yield return Until(player, 0.9f);
                sheet.Take(cam, 6, row);
                yield return Until(player, 9f);
                player.Equip(A<WeaponDefinition>("W_Bow"));
                yield return Frames(45);
                player.TryStartDraw();
                yield return Frames(70);
                sheet.Take(cam, 7, row);
            }

            sheet.Save("first_person");
