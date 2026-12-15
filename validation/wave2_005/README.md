# MySQL role database migration slice

`MySqlRoleDB.cs` supplies a provider-neutral `DbConnection`/`DbCommand`/`DbTransaction` adapter for the MySQL role schema, the original schema version upgrade chain, and first-pass Human/ Hero lookup, search, listing, soft-delete, selection, rename, login timestamp, gold adjustment, and physical Human erase operations. SQL values use positional `?` inputs translated to ADO parameters; dynamic identifiers are static allowlisted table names.

This is not yet a replacement for the 6,200-line Delphi unit. Full `THumData`/`THeroData` mapping and their per-table ability, magic, status, quest, variables, item property and custom money load/save paths remain pending the compatible packed record codecs. Hero create/delete/save/rename/assess, rank queries, player transfer, custom money and the rest of the concrete `RoleDB` inheritance integration also remain pending. The adapter avoids placeholder behavior for those paths and does not claim they are implemented.

The validation uses an in-memory ADO.NET probe provider. It checks command parameterization, transaction commit/rollback lifetime, the supported 20220105 to 20220219 migration edge, selected query mapping, and parameterized multi-table erase. It does not replace live compatibility testing against the deployed MySQL server/provider and real role database.
