"""Pure-Python debounced, deduplicated, single-worker, latest-wins preview scheduler.

Zero Qt dependencies so core scheduling invariants can be verified deterministically
with an injectable monotonic clock and mock builders.
"""
from __future__ import annotations

from dataclasses import dataclass
import json
import threading
import time
from typing import Any, Callable, Optional


@dataclass(frozen=True)
class PreviewWork:
    """A due preview build job dequeued for background execution."""
    version: int
    signature: str
    payload: Any


def parameter_signature(active_key: Optional[str], active_file: Any, values: dict) -> str:
    """Compute a deterministic, order-independent signature for preview deduplication."""
    file_token = str(active_file) if active_file is not None else ""
    try:
        vals_json = json.dumps(values, ensure_ascii=False, sort_keys=True, separators=(",", ":"))
    except TypeError:
        vals_json = repr(sorted((str(k), repr(v)) for k, v in (values or {}).items()))
    return f"{active_key or ''}|{file_token}|{vals_json}"


class PreviewScheduler:
    """Thread-safe state machine for debounced, single-worker, latest-wins preview updates."""

    def __init__(self, debounce_ms: int = 220, clock_ms: Optional[Callable[[], int]] = None):
        self._lock = threading.Lock()
        self._debounce_ms = max(0, int(debounce_ms))
        self._clock_ms = clock_ms or (lambda: int(time.monotonic() * 1000))

        self._latest_version = 0
        self._has_pending = False
        self._pending_version = 0
        self._pending_signature = ""
        self._pending_payload: Any = None
        self._pending_due_ms = 0

        self._running = False
        self._running_version = 0
        self._running_signature = ""

        self._has_applied = False
        self._last_applied_result: Any = None
        self._last_applied_signature = ""
        self._last_error: Optional[Exception] = None
        self._state = "idle"

        self._execution_count = 0
        self._superseded_count = 0
        self._dedup_skip_count = 0
        self._disposed = False

    @property
    def debounce_ms(self) -> int:
        with self._lock:
            return self._debounce_ms

    @property
    def state(self) -> str:
        with self._lock:
            return self._state

    @property
    def latest_version(self) -> int:
        with self._lock:
            return self._latest_version

    @property
    def has_pending(self) -> bool:
        with self._lock:
            return self._has_pending

    @property
    def is_running(self) -> bool:
        with self._lock:
            return self._running

    @property
    def has_applied(self) -> bool:
        with self._lock:
            return self._has_applied

    @property
    def last_applied_result(self) -> Any:
        with self._lock:
            return self._last_applied_result

    @property
    def last_applied_signature(self) -> str:
        with self._lock:
            return self._last_applied_signature

    @property
    def last_error(self) -> Optional[Exception]:
        with self._lock:
            return self._last_error

    @property
    def execution_count(self) -> int:
        with self._lock:
            return self._execution_count

    @property
    def superseded_count(self) -> int:
        with self._lock:
            return self._superseded_count

    @property
    def dedup_skip_count(self) -> int:
        with self._lock:
            return self._dedup_skip_count

    def next_delay_ms(self) -> Optional[int]:
        """Milliseconds remaining until pending work is due, or None if idle/running."""
        with self._lock:
            if self._disposed or self._running or not self._has_pending:
                return None
            diff = self._pending_due_ms - self._clock_ms()
            return 0 if diff <= 0 else int(diff)

    def request(self, payload: Any, signature: str, immediate: bool = False) -> int:
        """Enqueue a new preview request with debounce and signature deduplication."""
        sig = signature or ""
        with self._lock:
            if self._disposed:
                return self._latest_version
            now = self._clock_ms()
            if sig:
                if self._has_pending and self._pending_signature == sig:
                    if immediate and self._pending_due_ms > now:
                        self._pending_due_ms = now
                    self._dedup_skip_count += 1
                    return self._pending_version
                if not self._has_pending and self._running and self._running_signature == sig:
                    self._dedup_skip_count += 1
                    return self._running_version
                if (not self._has_pending and not self._running
                        and self._has_applied and self._last_applied_signature == sig):
                    self._dedup_skip_count += 1
                    return self._latest_version

            if self._has_pending:
                self._superseded_count += 1

            self._latest_version += 1
            self._has_pending = True
            self._pending_version = self._latest_version
            self._pending_signature = sig
            self._pending_payload = payload
            self._pending_due_ms = now if immediate else (now + self._debounce_ms)
            self._state = "pending"
            return self._pending_version

    def take_due(self) -> Optional[PreviewWork]:
        """Dequeue pending work if idle and debounce window has elapsed."""
        with self._lock:
            if self._disposed or self._running or not self._has_pending:
                return None
            if self._clock_ms() < self._pending_due_ms:
                return None

            self._running = True
            self._running_version = self._pending_version
            self._running_signature = self._pending_signature
            work = PreviewWork(
                version=self._pending_version,
                signature=self._pending_signature,
                payload=self._pending_payload,
            )
            self._has_pending = False
            self._pending_payload = None
            self._pending_signature = ""
            self._execution_count += 1
            self._state = "running"
            return work

    def complete(self, version: int, result: Any) -> bool:
        """Record successful worker completion; returns True iff result should be applied."""
        with self._lock:
            completed_sig = ""
            if self._running and self._running_version == version:
                completed_sig = self._running_signature
                self._running = False
                self._running_signature = ""

            if self._disposed or version != self._latest_version:
                self._superseded_count += 1
                if self._has_pending and not self._disposed:
                    self._state = "pending"
                return False

            self._has_applied = True
            self._last_applied_result = result
            self._last_applied_signature = completed_sig
            self._last_error = None
            self._state = "applied"
            return True

    def fail(self, version: int, error: Exception) -> bool:
        """Record worker failure without overwriting last_applied_result."""
        with self._lock:
            if self._running and self._running_version == version:
                self._running = False
                self._running_signature = ""

            if self._disposed or version != self._latest_version:
                self._superseded_count += 1
                if self._has_pending and not self._disposed:
                    self._state = "pending"
                return False

            self._last_error = error
            self._state = "failed"
            return True

    def mark_applied(self, signature: str, result: Any) -> None:
        """Synchronize applied state after a synchronous build/open without running a worker."""
        with self._lock:
            if self._disposed:
                return
            self._has_pending = False
            self._pending_payload = None
            self._pending_signature = ""
            self._latest_version += 1
            self._has_applied = True
            self._last_applied_result = result
            self._last_applied_signature = signature or ""
            self._last_error = None
            self._state = "applied"

    def cancel_pending(self) -> None:
        """Invalidate pending and in-flight work while preserving last applied result."""
        with self._lock:
            if self._disposed:
                return
            had_work = self._has_pending or self._running
            self._has_pending = False
            self._pending_payload = None
            self._pending_signature = ""
            if had_work:
                self._latest_version += 1
                self._state = "cancelled"

    def invalidate_signature(self) -> None:
        """Clear applied signature so the next identical request forces a rebuild."""
        with self._lock:
            self._last_applied_signature = ""

    def dispose(self) -> None:
        """Mark scheduler disposed so all future or in-flight completions are ignored."""
        with self._lock:
            self._disposed = True
            self._has_pending = False
            self._pending_payload = None
            self._pending_signature = ""
            self._latest_version += 1
            self._state = "cancelled"
