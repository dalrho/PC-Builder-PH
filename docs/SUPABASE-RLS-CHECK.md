# Focused Supabase RLS check

This smoke check covers the classroom security boundary without an admin account or service-role key:

- Anonymous visitors can read catalog categories and cannot update the catalog.
- A signed-in user can create, read, update, and delete their own saved build.
- A second signed-in user cannot read or change the first user's build or its items.

The script creates one temporary build and build item for User A, then deletes the build. It uses the public publishable/anon key and the users' access tokens. Do not use a service-role key.

## Run it

Use two ordinary test accounts in the deployed Supabase project. Set the following environment variables in a local shell; do not save token values in the repository or paste them into chat:

```sh
export SUPABASE_URL='https://your-project.supabase.co'
export SUPABASE_PUBLISHABLE_KEY='your-public-publishable-key'
export USER_A_ID='uuid-for-test-account-a'
export USER_A_ACCESS_TOKEN='access-token-for-test-account-a'
export USER_B_ID='uuid-for-test-account-b'
export USER_B_ACCESS_TOKEN='access-token-for-test-account-b'
bash scripts/verify-supabase-rls.sh
```

The script prints a PASS line for each assertion and exits nonzero at the first failure. It does not print credentials. If a request fails halfway through, it attempts to remove User A's temporary build on exit.

## Current status

The migration's policies grant anonymous catalog reads, deny anonymous catalog writes, and scope saved builds/items to `auth.uid()`. The repeatable smoke check is ready, but live execution still requires the deployed URL, public key, and two test-account tokens. Admin catalog editing and admin-role checks are intentionally outside this classroom scope.
