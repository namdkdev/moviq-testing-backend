CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

START TRANSACTION;
CREATE TABLE events (
    id uuid NOT NULL,
    title character varying(150) NOT NULL,
    starts_at timestamp with time zone NOT NULL,
    capacity integer NOT NULL,
    created_at timestamp with time zone NOT NULL,
    CONSTRAINT "PK_events" PRIMARY KEY (id),
    CONSTRAINT events_capacity_valid CHECK (capacity BETWEEN 1 AND 10000),
    CONSTRAINT events_title_valid CHECK (char_length(btrim(title)) BETWEEN 1 AND 150)
);

CREATE TABLE registrations (
    id bigint GENERATED ALWAYS AS IDENTITY,
    event_id uuid NOT NULL,
    name character varying(100) NOT NULL,
    email_normalized character varying(254) NOT NULL,
    owner_session_hash character varying(64) NOT NULL,
    status character varying(10) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    cancelled_at timestamp with time zone,
    CONSTRAINT "PK_registrations" PRIMARY KEY (id),
    CONSTRAINT registrations_cancellation_consistent CHECK ((status = 'CANCELLED' AND cancelled_at IS NOT NULL) OR (status IN ('CONFIRMED', 'WAITLISTED') AND cancelled_at IS NULL)),
    CONSTRAINT registrations_email_valid CHECK (char_length(email_normalized) BETWEEN 3 AND 254 AND email_normalized = btrim(email_normalized)),
    CONSTRAINT registrations_name_valid CHECK (char_length(btrim(name)) BETWEEN 1 AND 100),
    CONSTRAINT registrations_session_hash_valid CHECK (owner_session_hash ~ '^[0-9a-f]{64}$'),
    CONSTRAINT registrations_status_valid CHECK (status IN ('CONFIRMED', 'WAITLISTED', 'CANCELLED')),
    CONSTRAINT "FK_registrations_events_event_id" FOREIGN KEY (event_id) REFERENCES events (id) ON DELETE RESTRICT
);

CREATE INDEX events_start_order ON events (starts_at, id);

CREATE INDEX registrations_event_status_order ON registrations (event_id, status, id);

CREATE UNIQUE INDEX registrations_one_active_email ON registrations (event_id, email_normalized) WHERE status IN ('CONFIRMED', 'WAITLISTED');

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261221025205_InitialCreate', '10.0.16');

COMMIT;

