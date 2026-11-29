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
-- All clients must be quiescent and all unknown outcomes resolved before rollback.
LOCK TABLE public.equipment_operation_receipts IN ACCESS EXCLUSIVE MODE;
DO $$ BEGIN
 IF EXISTS(SELECT 1 FROM public.equipment_operation_receipts) THEN
 RAISE EXCEPTION 'Receipt history exists: rollback prohibited; resolve clients and review retention first'; END IF;
END $$;
DROP TABLE public.equipment_operation_receipts;
DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261128000100_EquipmentOperationReceipts';
COMMIT;
