-- REVIEW ONLY. No rollback execution authorized. Never remove populated advanced state.
\set ON_ERROR_STOP on
BEGIN;
SET LOCAL lock_timeout='8s';
SET LOCAL statement_timeout='30s';
SET LOCAL search_path=pg_catalog,public;
DO $$ BEGIN
 IF current_database()<>'ashenfall_09b3_test' OR current_user<>'postgres' OR session_user<>'postgres' OR inet_server_addr() IS NULL
 OR inet_server_addr() NOT IN ('127.0.0.1'::inet,'::1'::inet) OR inet_server_port() IS DISTINCT FROM 5432
 OR current_setting('server_version_num')::integer NOT BETWEEN 180000 AND 189999
 OR (SELECT system_identifier::text FROM pg_control_system())<>'7708337984335018212'
 THEN RAISE EXCEPTION 'advanced rollback target mismatch'; END IF;
END; $$;
SELECT pg_advisory_xact_lock(1095977030,1128354865);
-- Same advisory-first, deterministic table-lock order as forward/provisioning. Block all inserts before emptiness.
LOCK TABLE public."__EFMigrationsHistory",public.advanced_encounter_runs,public.advanced_gameplay_policies,
 public.advanced_ground_drops,public.advanced_item_instances,public.advanced_item_sockets,public.advanced_operation_receipts,
 public.catalog_releases,public.character_equipment,public.owned_items,public.player_characters IN ACCESS EXCLUSIVE MODE;
DO $$ BEGIN
 IF (SELECT count(*) FROM public."__EFMigrationsHistory")<>3 OR EXISTS(
 SELECT 1 FROM (VALUES ('20261115111756_InitialRpgCatalog','8.0.11'),
 ('20261128000100_EquipmentOperationReceipts','8.0.11'),
 ('20261206000100_AdvancedEquipmentAndLoot','8.0.11')) expected(id,version)
 WHERE NOT EXISTS(SELECT 1 FROM public."__EFMigrationsHistory" actual WHERE actual."MigrationId"=expected.id AND actual."ProductVersion"=expected.version))
 THEN RAISE EXCEPTION 'advanced marker required: exact complete marker set differs'; END IF;
 IF EXISTS(SELECT 1 FROM public.advanced_operation_receipts) OR EXISTS(SELECT 1 FROM public.advanced_ground_drops)
 OR EXISTS(SELECT 1 FROM public.advanced_encounter_runs) OR EXISTS(SELECT 1 FROM public.advanced_item_sockets)
 OR EXISTS(SELECT 1 FROM public.advanced_item_instances) OR EXISTS(SELECT 1 FROM public.advanced_gameplay_policies)
 THEN RAISE EXCEPTION 'retain advanced data: disable feature instead of schema rollback'; END IF;
 PERFORM pg_stat_clear_snapshot();IF EXISTS(SELECT 1 FROM pg_stat_activity WHERE datname=current_database() AND pid<>pg_backend_pid())THEN RAISE EXCEPTION 'quiescence required';END IF;
END; $$;
DROP TRIGGER advanced_owned_consistency ON public.owned_items;
DROP TRIGGER advanced_owned_guard ON public.owned_items;
DROP TRIGGER advanced_publication_guard ON public.catalog_releases;
DROP TRIGGER advanced_equipment_socket_guard ON public.character_equipment;
DROP TABLE public.advanced_operation_receipts;
DROP TABLE public.advanced_item_sockets;
DROP TABLE public.advanced_item_instances;
DROP TABLE public.advanced_ground_drops;
DROP TABLE public.advanced_encounter_runs;
DROP TABLE public.advanced_gameplay_policies;
DROP FUNCTION public.advanced_publication_guard();
DROP FUNCTION public.advanced_equipment_socket_guard();
DROP FUNCTION public.advanced_instance_consistency();
DROP FUNCTION public.advanced_claim_consistency();
DROP FUNCTION public.advanced_socket_consistency();
DROP FUNCTION public.advanced_socket_guard();
DROP FUNCTION public.advanced_owned_guard();
DROP FUNCTION public.advanced_instance_guard();
DROP FUNCTION public.advanced_lifecycle_guard();
DELETE FROM public."__EFMigrationsHistory" WHERE "MigrationId"='20261206000100_AdvancedEquipmentAndLoot';
COMMIT;
