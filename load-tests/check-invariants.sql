DO $$
BEGIN
  IF EXISTS (
    SELECT e.id FROM events e LEFT JOIN registrations r ON r.event_id = e.id
    GROUP BY e.id, e.capacity
    HAVING count(*) FILTER (WHERE r.status = 'CONFIRMED') > e.capacity
      OR (count(*) FILTER (WHERE r.status = 'WAITLISTED') > 0 AND count(*) FILTER (WHERE r.status = 'CONFIRMED') < e.capacity)
  ) THEN RAISE EXCEPTION 'Capacity or waitlist invariant failed'; END IF;
  IF EXISTS (
    SELECT event_id, email_normalized FROM registrations
    WHERE status IN ('CONFIRMED', 'WAITLISTED') GROUP BY event_id, email_normalized HAVING count(*) > 1
  ) THEN RAISE EXCEPTION 'Duplicate active email'; END IF;
END $$;
SELECT 'All capacity, waitlist and active-email invariants passed' AS result;
