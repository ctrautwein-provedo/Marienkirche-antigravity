"use client";

import { CheckCircle2, FileCheck2, History, Save } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";
import {
  approveCouncilProtocolAction,
  saveCouncilDraftAction,
} from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { Card } from "@/components/ui/Card";
import { FieldLabel, Input, Textarea } from "@/components/ui/FormControls";
import { MarkdownView } from "@/components/ui/MarkdownView";
import { Modal } from "@/components/ui/Modal";
import { PageHeader } from "@/components/ui/PageHeader";
import { formatFullGermanDateTime, formatIsoTimestamp } from "@/lib/format";
import { CouncilMeeting } from "@/lib/types";

export function CouncilDetailClient({ meeting }: { meeting: CouncilMeeting }) {
  const router = useRouter();
  const [draftMd, setDraftMd] = useState(
    meeting.draftProtocolMarkdown ??
      `## Protokoll: ${meeting.title}\n\n**Ort:** ${meeting.location}\n\n### TOP 1: Begrüßung & Beschlussfähigkeit\n`
  );
  const [summary, setSummary] = useState("");
  const [approveModal, setApproveModal] = useState(false);
  const [approvalNumber, setApprovalNumber] = useState(
    meeting.approvalNumber ?? "KV-2026-11"
  );
  const [approvedOn, setApprovedOn] = useState(
    meeting.protocolApprovedOn ?? new Date().toISOString().slice(0, 10)
  );
  const [approvedNote, setApprovedNote] = useState(
    meeting.approvedInMeetingNote ?? "Einstimmig abgenommen"
  );
  const [feedback, setFeedback] = useState<string | null>(null);

  async function handleSaveDraft() {
    const res = await saveCouncilDraftAction(meeting.id, draftMd, summary || null);
    if (res.ok) {
      setSummary("");
      setFeedback("Vorläufiges Protokoll gespeichert.");
      router.refresh();
    } else {
      setFeedback(res.error);
    }
  }

  async function handleApprove(e: React.FormEvent) {
    e.preventDefault();
    const res = await approveCouncilProtocolAction(meeting.id, {
      approvalNumber,
      approvedOn,
      approvedInMeetingNote: approvedNote,
      finalMarkdown: draftMd,
    });
    if (res.ok) {
      setApproveModal(false);
      setFeedback("Protokoll offiziell abgenommen und archiviert.");
      router.refresh();
    } else {
      setFeedback(res.error);
    }
  }

  return (
    <div className="space-y-6">
      <PageHeader
        backHref="/kirchenvorstand"
        backLabel="Zurück zum Kirchenvorstand"
        overline="Leitung · Kirchenvorstand"
        title={meeting.title}
        subtitle={`${formatFullGermanDateTime(meeting.startLocal)} · ${meeting.location}`}
        actions={
          meeting.protocolStatus !== "Approved" ? (
            <Button size="md" onClick={() => setApproveModal(true)}>
              <FileCheck2 className="w-4 h-4" />
              <span>Protokoll abnehmen</span>
            </Button>
          ) : undefined
        }
      />

      <Card variant="hero">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex flex-wrap gap-5 text-xs text-[var(--text-main)]">
            <span>
              <strong>Protokollant:</strong>{" "}
              {meeting.minuteTakerDisplayName ?? "Offen"}
            </span>
            <span>
              <strong>Andacht:</strong> {meeting.devotionDisplayName ?? "Offen"}
              {meeting.devotionTopic ? ` (${meeting.devotionTopic})` : ""}
            </span>
          </div>

          <Badge
            variant={
              meeting.protocolStatus === "Approved"
                ? "success"
                : meeting.protocolStatus === "Draft"
                ? "gold"
                : "neutral"
            }
          >
            {meeting.protocolStatus === "Approved"
              ? `Abgenommen · ${meeting.approvalNumber}`
              : meeting.protocolStatus === "Draft"
              ? "Vorläufiger Entwurf"
              : "Noch kein Protokoll"}
          </Badge>
        </div>
      </Card>

      {feedback && (
        <div className="px-4 py-2.5 rounded-xl bg-[var(--success-soft)] text-[var(--success)] text-sm font-medium">
          {feedback}
        </div>
      )}

      {meeting.agendaMarkdown && (
        <Card>
          <h2 className="text-sm font-bold uppercase tracking-wider text-[var(--text-muted)] mb-2">
            Tagesordnung
          </h2>
          <MarkdownView content={meeting.agendaMarkdown} />
        </Card>
      )}

      {meeting.protocolStatus === "Approved" && meeting.approvedProtocolMarkdown ? (
        <Card>
          <div className="flex items-center justify-between gap-2 pb-3 mb-4 border-b border-[var(--border-soft)]">
            <div className="flex items-center gap-2 text-sm font-bold text-[var(--success)]">
              <CheckCircle2 className="w-4 h-4" />
              <span>
                Abgenommenes Protokoll ({meeting.approvalNumber}) ·{" "}
                {meeting.protocolApprovedOn}
              </span>
            </div>
            <Badge variant="success">{meeting.approvedInMeetingNote}</Badge>
          </div>
          <MarkdownView content={meeting.approvedProtocolMarkdown} />
        </Card>
      ) : (
        <Card className="space-y-4">
          <h2 className="text-base font-bold">Vorläufiges Protokoll bearbeiten</h2>
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
            <Textarea
              rows={14}
              value={draftMd}
              onChange={(e) => setDraftMd(e.target.value)}
              className="font-mono"
            />
            <div className="p-4 rounded-xl bg-[var(--bg-canvas)] border border-[var(--border-soft)] overflow-y-auto max-h-[380px]">
              <MarkdownView content={draftMd} />
            </div>
          </div>
          <div className="flex flex-col sm:flex-row gap-2">
            <Input
              type="text"
              value={summary}
              onChange={(e) => setSummary(e.target.value)}
              placeholder="Änderungsnotiz (optional)…"
              className="flex-1"
            />
            <Button onClick={handleSaveDraft}>
              <Save className="w-4 h-4" />
              <span>Entwurf speichern</span>
            </Button>
          </div>
        </Card>
      )}

      {(meeting.revisions?.length ?? 0) > 0 && (
        <Card>
          <h2 className="text-sm font-bold mb-3 flex items-center gap-2">
            <History className="w-4 h-4 text-[var(--brand-primary)]" />
            <span>Protokoll-Historie</span>
          </h2>
          <div className="divide-y divide-[var(--border-soft)] text-xs">
            {meeting.revisions!.map((r) => (
              <div key={r.id} className="py-2 flex items-center justify-between gap-2">
                <div>
                  <span className="font-semibold">{r.summary}</span>{" "}
                  <span className="text-[var(--text-muted)]">
                    · {r.editedByDisplayName ?? "KV"}
                  </span>
                </div>
                <span className="text-[var(--text-muted)]">
                  {formatIsoTimestamp(r.editedAt)}
                </span>
              </div>
            ))}
          </div>
        </Card>
      )}

      <Modal
        open={approveModal}
        onClose={() => setApproveModal(false)}
        title="Protokoll offiziell abnehmen"
      >
        <form onSubmit={handleApprove} className="space-y-3.5">
          <div>
            <FieldLabel>Protokoll- / Beschlussnummer *</FieldLabel>
            <Input
              type="text"
              required
              value={approvalNumber}
              onChange={(e) => setApprovalNumber(e.target.value)}
            />
          </div>
          <div>
            <FieldLabel>Abgenommen am *</FieldLabel>
            <Input
              type="date"
              required
              value={approvedOn}
              onChange={(e) => setApprovedOn(e.target.value)}
            />
          </div>
          <div>
            <FieldLabel>Abstimmungsvermerk</FieldLabel>
            <Input
              type="text"
              value={approvedNote}
              onChange={(e) => setApprovedNote(e.target.value)}
              placeholder="z. B. Einstimmig abgenommen (8 Ja, 0 Nein)"
            />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <Button
              type="button"
              variant="outline"
              onClick={() => setApproveModal(false)}
            >
              Abbrechen
            </Button>
            <Button type="submit">Endgültig abnehmen</Button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
