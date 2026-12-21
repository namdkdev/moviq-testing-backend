import http from 'k6/http';
import { check, sleep } from 'k6';
import { Trend, Counter } from 'k6/metrics';

const base = __ENV.BASE_URL || 'http://api:8080';
const origin = __ENV.APP_ORIGIN || 'http://127.0.0.1:3000';
const workload = __ENV.WORKLOAD || 'many';
const signupDuration = new Trend('signup_duration', true);
const confirmed = new Counter('confirmed');
const waitlisted = new Counter('waitlisted');
const cancelled = new Counter('cancelled');
export const options = { vus: Number(__ENV.VUS || 20), duration: __ENV.DURATION || '60s', thresholds: { checks: ['rate==1'], http_req_failed: ['rate<0.01'] }, summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(95)', 'p(99)'] };
const params = { headers: { 'Content-Type': 'application/json', Origin: origin }, timeout: '15s' };

export function setup() {
  const ids = []; const run = Date.now().toString();
  for (let i = 0; i < (workload === 'hot' ? 1 : 12); i++) {
    const result = http.post(`${base}/api/events`, JSON.stringify({ title: `Load test ${workload} ${run} ${i}`, startsAt: new Date(Date.now() + 7 * 86400000).toISOString(), capacity: 20 }), params);
    if (result.status !== 201) throw new Error(`Setup failed: HTTP ${result.status}`);
    ids.push(result.json('event.id'));
  }
  return { ids, run };
}

export default function(data) {
  const event = data.ids[(__VU + __ITER) % data.ids.length];
  const result = http.post(`${base}/api/events/${event}/registrations`, JSON.stringify({ name: `Guest ${__VU}-${__ITER}`, email: `run${data.run}-vu${__VU}-i${__ITER}@example.com` }), { ...params, tags: { name: 'signup' } });
  signupDuration.add(result.timings.duration);
  const ok = check(result, { 'registration succeeds': r => r.status === 201 });
  if (ok) {
    const registration = result.json('registration');
    if (registration.status === 'CONFIRMED') confirmed.add(1); else waitlisted.add(1);
    if (__ITER % 3 === 0) {
      const cancel = http.post(`${base}/api/events/${event}/registrations/${registration.id}/cancel`, '{}', { ...params, tags: { name: 'cancel' } });
      if (check(cancel, { 'owned cancellation succeeds': r => r.status === 200 })) cancelled.add(1);
    }
  }
  sleep(0.15);
}

export function handleSummary(data) {
  const report = { workload, vus: options.vus, duration: options.duration, base, ...data };
  return { stdout: JSON.stringify({ workload, vus: options.vus, requests: data.metrics.http_reqs?.values, signup_duration: data.metrics.signup_duration?.values, failures: data.metrics.http_req_failed?.values, checks: data.metrics.checks?.values }, null, 2) + '\n', [`/results/${workload}-${options.vus}.json`]: JSON.stringify(report, null, 2) };
}
