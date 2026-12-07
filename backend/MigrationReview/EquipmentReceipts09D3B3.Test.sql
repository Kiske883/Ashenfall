-- Explicit opt-in only. Never run at API startup. Isolated test database and pinned cluster only.
\set ON_ERROR_STOP on
BEGIN;
SET LOCAL lock_timeout='5s';
DO $$ BEGIN
 IF current_database()<>'ashenfall_09b3_test' OR current_user<>'postgres'
 OR inet_server_port() IS DISTINCT FROM 5432 OR inet_server_addr() IS NULL OR inet_server_addr() NOT IN ('127.0.0.1'::inet,'::1'::inet)
 OR (SELECT system_identifier::text FROM pg_control_system())<>'7708337984335018212'
 THEN RAISE EXCEPTION 'Equipment receipt migration: wrong isolated database or cluster'; END IF;
END $$;
CREATE TABLE public.equipment_operation_receipts (
 character_id uuid NOT NULL REFERENCES public.player_characters(id) ON DELETE RESTRICT,
 operation_id uuid NOT NULL CHECK (operation_id<>'00000000-0000-0000-0000-000000000000'::uuid),
 request_sha256 varchar(64) NOT NULL CHECK (request_sha256 ~ '^[0-9a-f]{64}$'),
 outcome_json jsonb NOT NULL CHECK (jsonb_typeof(outcome_json)='object'),
 created_at timestamptz NOT NULL DEFAULT now(),
 PRIMARY KEY(character_id,operation_id)
);
REVOKE ALL ON public.equipment_operation_receipts FROM PUBLIC;
GRANT SELECT,INSERT ON public.equipment_operation_receipts TO ashenfall_app;
INSERT INTO public."__EFMigrationsHistory" ("MigrationId","ProductVersion") VALUES ('20261128000100_EquipmentOperationReceipts','8.0.11');
COMMIT;
