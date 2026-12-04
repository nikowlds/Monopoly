namespace Monopoly.Core.Validation
{
    public class BoardValidationError
    {
        public BoardValidationError(BoardValidationErrorCode code, string message)
        {
            Code = code;
            Message = message;
        }

        public BoardValidationErrorCode Code { get; }
        public string Message { get; }

        public override string ToString()
        {
            return "[" + Code + "] " + Message;
        }
    }
}
