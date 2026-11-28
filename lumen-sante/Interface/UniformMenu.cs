using System;
using System.Linq;
using Rage;
using Rage.Native;
using RAGENativeUI;
using RAGENativeUI.Elements;
using lumen_sante.Gameplay;
using static lumen_sante.Gameplay.DoctorProfiles;

namespace lumen_sante.Interface
{
    // Editor for ambient staff uniforms. The preview is an isolated freemode ped;
    // neither the player nor a working staff member is used as the editing target.
    internal sealed class UniformMenu
    {
        // UIMenu exposes its selection bookkeeping to derived menus; keep ClearPage
        // equivalent to DoctorMenu's profile menu when replacing a menu page.
        private sealed class UniformUIMenu : UIMenu
        {
            internal UniformUIMenu() : base("Lumen Santé", "Uniformes da equipe") { }

            internal void ClearPage()
            {
                if (HoveredItem >= 0 && HoveredItem < MenuItems.Count)
                    MenuItems[HoveredItem].Hovered = false;
                HoveredItem = -1;
                Clear();
            }
        }

        private static readonly string[] Roles = { "doctor", "surgeon", "nurse" };
        private static readonly string[] RoleNames = { "Doctor", "Surgeon", "Enfermeira(o)" };
        private static readonly string[] Pieces = { "Cabeça", "Máscara", "Cabelo", "Braços", "Calça", "Mochila", "Calçado", "Acessório", "Camisa", "Colete", "Decalque", "Jaqueta" };
        private static readonly string[] Props =
        {
            "Chapéu", "Óculos", "Brincos", "Acessório de boca", "Mão esquerda", "Mão direita", "Relógio",
            "Pulseira", "Quadril", "Pé esquerdo", "Pé direito", "Mão esquerda (físico)", "Mão direita (físico)"
        };
        private readonly UniformUIMenu menu;
        private readonly StaffRoster roster;
        private Ped preview;
        private Outfit draft;
        private int camera;
        private string role;
        private bool female;
        private bool escapeWasDown;

        internal UniformMenu(MenuPool pool, StaffRoster roster)
        {
            this.roster = roster;
            menu = new UniformUIMenu();
            menu.OnMenuClose += sender => CancelPreview();
            pool.Add(menu);
        }

        internal bool IsOpen => menu.Visible;

        internal void Close()
        {
            CancelPreview();
            menu.Visible = false;
        }

        internal void ProcessCloseShortcut()
        {
            bool down = Game.IsKeyDown(System.Windows.Forms.Keys.Escape);
            bool pressed = IsOpen && !Game.Console.IsOpen && down && !escapeWasDown;
            escapeWasDown = down;
            if (!IsOpen || Game.Console.IsOpen) return;
            NativeFunction.Natives.DISABLE_CONTROL_ACTION(0, 199, true);
            NativeFunction.Natives.DISABLE_CONTROL_ACTION(0, 200, true);
            NativeFunction.Natives.DISABLE_CONTROL_ACTION(2, 199, true);
            NativeFunction.Natives.DISABLE_CONTROL_ACTION(2, 200, true);
            if (pressed) Close();
        }

        internal void Open()
        {
            if (roster == null || !roster.Available || roster.Value == null)
            {
                Game.DisplayNotification("Cadastro persistente da equipe indisponível.");
                return;
            }
            Clear();
            menu.SubtitleText = "Uniformes da equipe";
            foreach (bool sex in new[] { false, true })
                foreach (int index in Enumerable.Range(0, Roles.Length))
                {
                    string selectedRole = Roles[index];
                    bool selectedFemale = sex;
                    var item = new UIMenuItem(RoleNames[index] + " · " + (sex ? "Feminino" : "Masculino"));
                    item.Activated += (sender, selected) => Begin(selectedRole, selectedFemale);
                    menu.AddItem(item);
                }
            menu.Visible = true;
        }

        private void Begin(string selectedRole, bool selectedFemale)
        {
            role = selectedRole;
            female = selectedFemale;
            Outfit original = roster.GetUniform(role, female);
            if (original == null) return;
            draft = Copy(original);
            Ped player = Game.LocalPlayer.Character;
            if (player == null || !player.Exists() || !player.IsAlive) return;
            try
            {
                Vector3 position = NativeFunction.Natives.GET_OFFSET_FROM_ENTITY_IN_WORLD_COORDS<Vector3>(player, 3f, 0f, 0f);
                preview = new Ped(new Model(female ? "mp_f_freemode_01" : "mp_m_freemode_01"), position, player.Heading);
                if (preview == null || !preview.Exists()) throw new InvalidOperationException("Modelo indisponível.");
                preview.IsPersistent = true;
                preview.IsPositionFrozen = true;
                preview.BlockPermanentEvents = true;
                NativeFunction.Natives.SET_ENTITY_COLLISION(preview, false, false);
                NativeFunction.Natives.SET_ENTITY_INVINCIBLE(preview, true);
                NativeFunction.Natives.SET_PED_CAN_PLAY_AMBIENT_ANIMS(preview, false);
                NativeFunction.Natives.SET_PED_CAN_PLAY_AMBIENT_BASE_ANIMS(preview, false);
                DoctorAppearance.Wear(preview, draft);
                StartCamera();
                ShowEditor();
            }
            catch (Exception error)
            {
                CancelPreview();
                Game.LogTrivial("[Lumen Santé] Falha na prévia do uniforme: " + error.Message);
                Game.DisplayNotification("Não foi possível abrir a prévia do uniforme.");
            }
        }

        private void ShowEditor()
        {
            Clear();
            menu.SubtitleText = RoleNames[Array.IndexOf(Roles, role)] + " · " + (female ? "Feminino" : "Masculino");
            for (int slot = 0; slot < Pieces.Length; slot++)
            {
                if (slot == 0 || slot == 2) continue;
                int component = slot;
                if (DoctorAppearance.Pieces(preview, component, false) > 0)
                    AddPiece(Pieces[component], component, false);
            }
            for (int slot = 0; slot < Props.Length; slot++)
            {
                int prop = slot;
                if (DoctorAppearance.Pieces(preview, prop, true) > 0) AddPiece(Props[prop], prop, true);
            }
            AddAction("Usar roupa atual do jogador", CapturePlayerUniform, false);
            AddAction("Restaurar padrão do plugin", Reset, true);
            AddAction("Salvar como padrão da equipe", Save, true);
            AddAction("Cancelar", () => { CancelPreview(); Open(); }, false);
        }

        private void AddPiece(string label, int slot, bool prop)
        {
            int[] pieces = prop ? draft.Props : draft.Pieces;
            int[] textures = prop ? draft.PropTextures : draft.Textures;
            int currentPiece = pieces[slot];
            int maximum = DoctorAppearance.Pieces(preview, slot, prop) - 1;
            var pieceItem = new UIMenuNumericScrollerItem<int>(label, "", prop ? -1 : 0,
                Math.Max(prop ? 0 : 1, maximum), 1)
            { Value = Math.Max(prop ? -1 : 0, Math.Min(maximum, currentPiece)), Enabled = prop || maximum > 0, AllowWrapAround = false };
            MenuPalette.Apply(pieceItem);
            UIMenuNumericScrollerItem<int> textureItem = null;
            pieceItem.IndexChanged += (sender, oldValue, newValue) =>
            {
                pieces[slot] = pieceItem.Value;
                textures[slot] = 0;
                int textureMaximum = TextureMaximum(slot, pieces[slot], prop);
                textureItem.Value = 0;
                textureItem.Maximum = Math.Max(1, textureMaximum);
                textureItem.Enabled = textureMaximum > 0;
                if (prop) DoctorAppearance.SetProp(preview, slot, pieces[slot], 0);
                else DoctorAppearance.SetPiece(preview, slot, pieces[slot], 0, draft.Palettes[slot]);
            };
            menu.AddItem(pieceItem);

            int maxTexture = TextureMaximum(slot, pieces[slot], prop);
            textureItem = new UIMenuNumericScrollerItem<int>("Textura · " + label, "", 0, Math.Max(1, maxTexture), 1)
            { Value = Math.Min(maxTexture, textures[slot]), Enabled = maxTexture > 0, AllowWrapAround = false };
            MenuPalette.Apply(textureItem);
            textureItem.IndexChanged += (sender, oldValue, newValue) =>
            {
                textures[slot] = textureItem.Value;
                if (prop) DoctorAppearance.SetProp(preview, slot, pieces[slot], textures[slot]);
                else DoctorAppearance.SetPiece(preview, slot, pieces[slot], textures[slot], draft.Palettes[slot]);
            };
            menu.AddItem(textureItem);
            if (!prop)
            {
                var paletteItem = new UIMenuNumericScrollerItem<int>("Paleta · " + label, "", 0, 3, 1)
                { Value = Math.Max(0, Math.Min(3, draft.Palettes[slot])), AllowWrapAround = false };
                MenuPalette.Apply(paletteItem);
                paletteItem.IndexChanged += (sender, oldValue, newValue) =>
                {
                    draft.Palettes[slot] = paletteItem.Value;
                    DoctorAppearance.SetPiece(preview, slot, pieces[slot], textures[slot], draft.Palettes[slot]);
                };
                menu.AddItem(paletteItem);
            }
        }

        private int TextureMaximum(int slot, int piece, bool prop) =>
            Math.Max(0, DoctorAppearance.Textures(preview, slot, piece, prop) - 1);

        private void Reset()
        {
            Profile template = DoctorProfiles.Create("Uniforme", female);
            draft = Copy(template.Outfits.First(item => item.Duty));
            DoctorAppearance.Wear(preview, draft);
            Game.DisplayNotification("Padrão aplicado à prévia. Salve para confirmar.");
            ShowEditor();
        }

        private void CapturePlayerUniform()
        {
            Ped player = Game.LocalPlayer.Character;
            var expected = new Model(female ? "mp_f_freemode_01" : "mp_m_freemode_01");
            if (player == null || !player.Exists() || player.Model.Hash != expected.Hash)
            {
                Game.DisplayNotification("Use um personagem freemode do mesmo sexo do uniforme selecionado para copiar a roupa.");
                return;
            }
            Outfit captured = DoctorAppearance.CaptureOutfit(player);
            captured.Id = draft.Id;
            captured.Name = draft.Name;
            captured.Duty = draft.Duty;
            // Clothing templates do not carry an employee's identity.
            foreach (int slot in new[] { 0, 2 })
            {
                captured.Pieces[slot] = draft.Pieces[slot];
                captured.Textures[slot] = draft.Textures[slot];
                captured.Palettes[slot] = draft.Palettes[slot];
            }
            draft = captured;
            DoctorAppearance.Wear(preview, draft);
            ShowEditor();
            Game.DisplayNotification("Roupa copiada para a prévia. Revise e salve como padrão da equipe.");
        }

        private void Save()
        {
            if (!ValidForPreview())
            {
                Game.DisplayNotification("Uma peça ou textura não existe para este modelo. Revise o uniforme antes de salvar.");
                return;
            }
            if (!roster.SaveUniform(role, female, Copy(draft)))
            {
                Game.DisplayNotification("Falha ao salvar uniforme; cadastro preservado.");
                return;
            }
            Game.DisplayNotification("Padrão salvo para esta função e sexo; equipe atualizada.");
            CancelPreview();
            Open();
        }

        private bool ValidForPreview()
        {
            if (preview == null || !preview.Exists()) return false;
            for (int slot = 0; slot < draft.Pieces.Length; slot++)
            {
                if (slot == 0 || slot == 2) continue; // Uniforms never replace the stored face or hair.
                int count = DoctorAppearance.Pieces(preview, slot, false);
                int piece = draft.Pieces[slot];
                if (count <= 0 || piece < 0 || piece >= count || draft.Palettes[slot] < 0 || draft.Palettes[slot] > 3 ||
                    draft.Textures[slot] < 0 || draft.Textures[slot] >= DoctorAppearance.Textures(preview, slot, piece, false)) return false;
            }
            for (int slot = 0; slot < draft.Props.Length; slot++)
            {
                int piece = draft.Props[slot];
                if (piece < 0) continue;
                if (piece >= DoctorAppearance.Pieces(preview, slot, true) || draft.PropTextures[slot] < 0 ||
                    draft.PropTextures[slot] >= DoctorAppearance.Textures(preview, slot, piece, true)) return false;
            }
            return true;
        }

        private void AddAction(string label, Action action, bool accent)
        {
            var item = new UIMenuItem(label);
            MenuPalette.Apply(item, accent ? ActionTone.Accent : ActionTone.Destructive);
            item.Activated += (sender, selected) => action();
            menu.AddItem(item);
        }

        private void StartCamera()
        {
            if (camera == 0) camera = NativeFunction.Natives.CREATE_CAM<int>("DEFAULT_SCRIPTED_CAMERA", true);
            Vector3 target = NativeFunction.Natives.GET_PED_BONE_COORDS<Vector3>(preview, 11816, 0f, 0f, 0f);
            Vector3 forward = NativeFunction.Natives.GET_ENTITY_FORWARD_VECTOR<Vector3>(preview);
            NativeFunction.Natives.SET_CAM_COORD(camera, target.X + forward.X * 2.7f, target.Y + forward.Y * 2.7f, target.Z + 0.15f);
            NativeFunction.Natives.POINT_CAM_AT_COORD(camera, target.X, target.Y, target.Z);
            NativeFunction.Natives.SET_CAM_FOV(camera, 45f);
            NativeFunction.Natives.RENDER_SCRIPT_CAMS(true, false, 0, true, false);
        }

        private void CancelPreview()
        {
            if (camera != 0)
            {
                NativeFunction.Natives.RENDER_SCRIPT_CAMS(false, false, 0, true, false);
                NativeFunction.Natives.DESTROY_CAM(camera, false);
                camera = 0;
            }
            if (preview != null && preview.Exists()) preview.Delete();
            preview = null;
            draft = null;
        }

        private void Clear()
        {
            menu.ClearPage();
        }

        private static Outfit Copy(Outfit value) => new Outfit
        {
            Id = value.Id, Name = value.Name, Duty = value.Duty,
            Pieces = (int[])value.Pieces.Clone(), Textures = (int[])value.Textures.Clone(),
            Palettes = (int[])value.Palettes.Clone(), Props = (int[])value.Props.Clone(),
            PropTextures = (int[])value.PropTextures.Clone()
        };
    }
}
