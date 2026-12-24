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
        /// <summary>What happens with the name, in words a child reads: what is sent, when, and who sees it.</summary>
        public static string Note => Loc.T("Your name and number are sent only when you ask the helper. Your teacher sees how much you ask. The AI does not see your name. Without a name you can do everything except ask the helper.");

        public static string Problem(Learner.Field field) => field switch
        {
            Learner.Field.Name => Loc.T("Write your name with letters, for example Ayşe K."),
            Learner.Field.Number => Loc.T("Write your school number with digits only."),
            Learner.Field.Code => Loc.T("Write the class code. Your teacher has it."),
            _ => "",
        };

        /// <summary>The button on the start screen: who plays now.</summary>
        public static string Button(Learner who) => (who == null ? Loc.T("Write your name") : Loc.Isolate(who.Name)) + "   (N)";
    }

    /// <summary>
    /// The card in front of the start screen that asks who plays (#213). It is the only place where a learner types, and
    /// nothing typed here reaches the AI. It can always be skipped: the game needs no name.
    /// </summary>
    public sealed class LearnerCard
    {
        readonly VisualElement root;
        readonly TextField name, number, code;
        readonly Label problem;
        readonly Action changed;
        Learner.Field wrong;

        public bool IsOpen { get; private set; }

        public LearnerCard(VisualElement root, Action changed)
        {
            (this.root, this.changed) = (root, changed);
            name = Field("learner-name", Learner.NameLimit);
            number = Field("learner-number", Learner.NumberLimit);
            code = Field("learner-code", Learner.CodeLimit);
            problem = root.Q<Label>("learner-problem");
            root.Q<Button>("learner-play").clicked += () => Submit();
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
            wrong = Learner.Field.None;
            Menus.Open(this);
            (name.value, number.value, code.value) = ("", "", Learner.SavedCode);
            root.style.display = DisplayStyle.Flex;
            Redraw();
            Focus(name);
            changed();
        }

        /// <summary>Enter: takes the name, or says what is not right and goes to that field.</summary>
        public bool Submit()
        {
            if (!IsOpen) return false;
            wrong = Learner.SignIn(name.value, number.value, code.value);
            Redraw();
            if (wrong == Learner.Field.None) Close();
            else Focus(wrong == Learner.Field.Name ? name : wrong == Learner.Field.Number ? number : code);
            return !IsOpen;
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
            root.Q<Button>("learner-play").text = LearnerText.Play;
            root.Q<Button>("learner-skip").text = LearnerText.Skip;
            problem.text = LearnerText.Problem(wrong);
            problem.style.display = wrong == Learner.Field.None ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
