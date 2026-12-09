namespace EditorService.Application.Authorization;

// Shared permission names matching the AuthService JWT contract.
// Keep Editor independent of AuthService's internal domain model.
public static class EditorPermissionNames
{
        public const string CLAIM_TYPE = "permission";

        public const string CREATE_GAME = "CreateGame";
        public const string EDIT_OWN_DRAFT = "EditOwnDraft";
        public const string EDIT_ANY_DRAFT = "EditAnyDraft";
        public const string PUBLISH_GAME = "PublishGame";
        public const string DELETE_GAME = "DeleteGame";
}
