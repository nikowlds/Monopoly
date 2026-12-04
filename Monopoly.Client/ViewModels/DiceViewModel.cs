using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Monopoly.Client.ViewModels
{
    /// <summary>
    /// The two dice in the middle of the board. The animation is only decoration: random faces flicker for a moment
    /// and then the real result from the server's DiceRolled event is shown. The client never decides the result.
    /// </summary>
    public sealed class DiceViewModel : ObservableObject
    {
        private const int AnimationStepMilliseconds = 70;
        private static int _animationMilliseconds = 1200;
        private const int FaceCount = 6;

        private readonly Random _decoration = new Random();
        private string _die1 = "?";
        private string _die2 = "?";
        private string _caption = "Czekamy na rzut kostkami";
        private bool _isRolling;
        private int _version;

        /// <summary>How long the flicker lasts. Pawns start walking after it.</summary>
        public static int AnimationMilliseconds
        {
            get { return _animationMilliseconds; }
        }

        /// <summary>Sets the length of the animation (from client.json); at least one second.</summary>
        public static void SetAnimationMilliseconds(int milliseconds)
        {
            _animationMilliseconds = milliseconds < 1000 ? 1000 : milliseconds;
        }

        public string Die1
        {
            get { return _die1; }
            private set { SetProperty(ref _die1, value); }
        }

        public string Die2
        {
            get { return _die2; }
            private set { SetProperty(ref _die2, value); }
        }

        public string Caption
        {
            get { return _caption; }
            private set { SetProperty(ref _caption, value); }
        }

        public bool IsRolling
        {
            get { return _isRolling; }
            private set { SetProperty(ref _isRolling, value); }
        }

        /// <summary>Shows the flicker, then the real result. A newer roll cancels an older animation.</summary>
        public async Task PlayAsync(int die1, int die2, string rollerName)
        {
            _version++;
            int myVersion = _version;
            IsRolling = true;
            Caption = rollerName + " rzuca kostkami...";

            int steps = Math.Max(1, _animationMilliseconds / AnimationStepMilliseconds);
            for (int step = 0; step < steps; step++)
            {
                Die1 = (_decoration.Next(FaceCount) + 1).ToString();
                Die2 = (_decoration.Next(FaceCount) + 1).ToString();
                await Task.Delay(AnimationStepMilliseconds);
                if (myVersion != _version)
                {
                    return;
                }
            }

            Die1 = die1.ToString();
            Die2 = die2.ToString();
            string text = rollerName + ": " + die1 + " + " + die2 + " = " + (die1 + die2);
            if (die1 == die2)
            {
                text += " (dubel!)";
            }
            Caption = text;
            IsRolling = false;
        }
    }
}
