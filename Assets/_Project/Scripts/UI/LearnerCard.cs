using System;
using FlyZone.Core;
using FlyZone.Core.Assistant;
using FlyZone.Core.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace FlyZone.UI.Hangar
{
    /// <summary>The words of the name card, in the player's language. Plain C#, so it is unit-tested (#213).</summary>
    public static class LearnerText
    {
        public static string Title => Loc.T("Hello! Who is playing?");
        public static string Name => Loc.T("Your name and the first letter of your surname");
        public static string Number => Loc.T("Your school number");
        public static string Code => Loc.T("Class code (your teacher has it)");
        public static string Play => Loc.T("Start   (Enter)");
        public static string Skip => Loc.T("Play without a name   (Esc)");
        public static string Checking => Loc.T("One moment…");
        /// <summary>What happens with the name, in words a child reads: where it goes and who sees it.</summary>
        public static string Note => Loc.T("Your name and number go to your class's list. Your teacher and the FlyZone team see that you play and how much you ask the helper. The AI does not see your name. You can also play without a name; only the helper does not answer then.");

        public static string Problem(Learner.Field field) => field switch
        {
            Learner.Field.Name => Loc.T("Write your name with letters, for example Ayşe K."),
            Learner.Field.Number => Loc.T("Write your school number with digits only."),
            Learner.Field.Code => Loc.T("Write the class code. Your teacher has it."),
            _ => "",
        };

        public static string Refused(JoinResult why) => why == JoinResult.NoClass
            ? Loc.T("There is no class here yet. You can play without a name.")
            : Loc.T("The class code is not right. Ask your teacher for it.");

        /// <summary>The button on the start screen: who plays now.</summary>
        public static string Button(Learner who) => (who == null ? Loc.T("Class sign-in") : Loc.Isolate(who.Name)) + "   (N)";
    }

    /// <summary>
    /// The card in front of the start screen that asks who plays (#213): signing in puts the learner on the class's list. It
    /// is the only place where a learner types, and nothing typed here reaches the AI. It can always be skipped: the game
    /// needs no name.
    /// </summary>
    public sealed class LearnerCard
    {
        readonly VisualElement root;
        readonly TextField name, number, code;
        readonly Label problem;
        readonly ClassService service;
        readonly Action changed;
        Learner.Field wrong;
        JoinResult? refused;
        Learner asked; // the card waits for the class's list

        public bool IsOpen { get; private set; }

        public LearnerCard(VisualElement root, ClassService service, Action changed)
        {
            (this.root, this.service, this.changed) = (root, service, changed);
            name = Field("learner-name", Learner.NameLimit);
            number = Field("learner-number", Learner.NumberLimit);
            code = Field("learner-code", Learner.CodeLimit);
            problem = root.Q<Label>("learner-problem");
            root.Q<Button>("learner-play").clicked += Submit;
            root.Q<Button>("learner-skip").clicked += Skip;
            root.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            root.style.display = DisplayStyle.None;
        }

        TextField Field(string id, int limit)
        {
            var field = root.Q<TextField>(id);
            field.maxLength = limit;
            return field;
        }

        void OnKey(KeyDownEvent press)
        {
            if (press.keyCode == KeyCode.Return || press.keyCode == KeyCode.KeypadEnter) Submit();
            else if (press.keyCode == KeyCode.Escape) Skip();
            else return;
            press.StopPropagation();
        }

        /// <summary>Empty for the next learner, except for the class code.</summary>
        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            (wrong, refused) = (Learner.Field.None, null);
            Menus.Open(this);
            (name.value, number.value, code.value) = ("", "", Learner.SavedCode);
            root.style.display = DisplayStyle.Flex;
            Redraw();
            Focus(name);
            changed();
        }

        /// <summary>Enter: signs the learner in, or says what is not right and goes to that field.</summary>
        public void Submit()
        {
            if (!IsOpen || asked != null) return;
            refused = null;
            wrong = Learner.Read(name.value, number.value, code.value, out asked);
            Redraw();
            if (wrong != Learner.Field.None) Focus(wrong == Learner.Field.Name ? name : wrong == Learner.Field.Number ? number : code);
            else
            {
                var learner = asked;
                service.Join(learner, result => { if (asked == learner) Answered(result); });
            }
        }

        // Without a connection the learner plays all the same.
        void Answered(JoinResult result)
        {
            if (result == JoinResult.Listed || result == JoinResult.Later)
            {
                asked.SignIn();
                if (result == JoinResult.Listed) service.CatchUp();
                Close();
                return;
            }
            (asked, refused) = (null, result);
            Redraw();
            Focus(code);
        }

        /// <summary>Esc: nobody is signed in, so the next learner never asks under the name of the last one.</summary>
        public void Skip()
        {
            if (!IsOpen) return;
            Learner.SignOut();
            Close();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            asked = null;
            Menus.Close(this);
            root.style.display = DisplayStyle.None;
            changed();
        }

        // The field can take the focus only once the card is laid out.
        void Focus(TextField field) => root.schedule.Execute(() => { if (IsOpen) field.Focus(); }).ExecuteLater(30);

        public void Redraw()
        {
            root.Q<Label>("learner-title").text = LearnerText.Title;
            root.Q<Label>("learner-name-label").text = LearnerText.Name;
            root.Q<Label>("learner-number-label").text = LearnerText.Number;
            root.Q<Label>("learner-code-label").text = LearnerText.Code;
            root.Q<Label>("learner-note").text = LearnerText.Note;
            var play = root.Q<Button>("learner-play");
            play.text = asked == null ? LearnerText.Play : LearnerText.Checking;
            play.SetEnabled(asked == null);
            root.Q<Button>("learner-skip").text = LearnerText.Skip;
            problem.text = refused.HasValue ? LearnerText.Refused(refused.Value) : LearnerText.Problem(wrong);
            problem.style.display = problem.text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
