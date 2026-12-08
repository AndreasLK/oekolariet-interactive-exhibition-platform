using System.Net;
using AuthService.Client.Accounts;

namespace AuthService.Presentation.Accounts;

// Translate API error codes into user-friendly Danish messages.
public static class AccountErrorMessages
{
        public static string FromException(
                HttpRequestException exception)
        {
                if (exception is AccountApiException apiException)
                {
                        string[] messages = apiException.ErrorCodes
                                .Select(TranslateErrorCode)
                                .Distinct()
                                .ToArray();

                        if (messages.Length > 0)
                        {
                                return string.Join(" ", messages);
                        }

                        if (apiException.ProblemTitle ==
                                "The last fully authorized account must be preserved.")
                        {
                                return "Den sidste fuldt autoriserede " +
                                        "brugerkonto skal bevares.";
                        }
                }

                return exception.StatusCode switch
                {
                        HttpStatusCode.BadRequest =>
                                "Kontrollér de indtastede oplysninger.",

                        HttpStatusCode.Unauthorized =>
                                "Din session er udløbet.",

                        HttpStatusCode.Forbidden =>
                                "Du har ikke rettigheder til denne handling.",

                        HttpStatusCode.NotFound =>
                                "Brugerkontoen findes ikke længere.",

                        HttpStatusCode.Conflict =>
                                "Handlingen er i konflikt med kontoens tilstand.",

                        HttpStatusCode.ServiceUnavailable =>
                                "Servicen er midlertidigt optaget. Prøv igen.",

                        _ => "Handlingen kunne ikke gennemføres."
                };
        }


        private static string TranslateErrorCode(string errorCode)
        {
                // Identity remains responsible for credential validation.
                return errorCode switch
                {
                        "PasswordTooShort" =>
                                "Adgangskoden er for kort.",

                        "PasswordRequiresDigit" =>
                                "Adgangskoden skal indeholde et tal.",

                        "PasswordRequiresLower" =>
                                "Adgangskoden skal indeholde et lille bogstav.",

                        "PasswordRequiresUpper" =>
                                "Adgangskoden skal indeholde et stort bogstav.",

                        "PasswordRequiresNonAlphanumeric" =>
                                "Adgangskoden skal indeholde et specialtegn.",

                        "PasswordRequiresUniqueChars" =>
                                "Adgangskoden skal indeholde flere forskellige tegn.",

                        "DuplicateUserName" =>
                                "Brugernavnet er allerede i brug.",

                        "InvalidUserName" =>
                                "Brugernavnet indeholder ugyldige tegn.",

                        "SessionHistoryExists" =>
                                "Kontoen har sessionshistorik og kan derfor " +
                                "ikke slettes. Deaktivér den i stedet.",

                        "ConcurrencyFailure" =>
                                "Kontoen er ændret samtidig. Opdater og prøv igen.",

                        _ => "En servervalidering kunne ikke gennemføres."
                };
        }
}
