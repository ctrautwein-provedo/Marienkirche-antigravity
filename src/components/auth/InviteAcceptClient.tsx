"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { acceptInvitationAction } from "@/app/actions/portal";
import { Badge } from "@/components/ui/Badge";
import { Button } from "@/components/ui/Button";
import { FieldLabel, Input } from "@/components/ui/FormControls";
import { UserInvitation } from "@/lib/types";

export function InviteAcceptClient({ invitation }: { invitation: UserInvitation }) {
  const router = useRouter();
  const [displayName, setDisplayName] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    const res = await acceptInvitationAction({
      token: invitation.token,
      displayName,
      password,
    });
    setLoading(false);
    if (!res.ok) {
      setError(res.error);
      return;
    }
    router.push("/");
    router.refresh();
  }

  return (
    <form onSubmit={handleSubmit} className="space-y-4">
      <div>
        <Badge variant="primary">Persönliche Einladung</Badge>
        <h1 className="text-xl font-bold mt-2">Willkommen im Gemeindeportal</h1>
        <p className="text-sm text-[var(--text-muted)] mt-1">
          Einladung für <strong>{invitation.email}</strong> (Rolle:{" "}
          {invitation.assignedRole}
          {invitation.targetGroupName ? ` · Gruppe: ${invitation.targetGroupName}` : ""}).
        </p>
      </div>

      {error && (
        <div className="px-3.5 py-2.5 rounded-xl bg-[var(--danger-soft)] text-[var(--danger)] text-xs font-medium">
          {error}
        </div>
      )}

      <div>
        <FieldLabel>Ihr Name *</FieldLabel>
        <Input
          type="text"
          required
          value={displayName}
          onChange={(e) => setDisplayName(e.target.value)}
          placeholder="Vor- und Nachname"
          className="h-10"
        />
      </div>

      <div>
        <FieldLabel>Passwort festlegen (mind. 8 Zeichen) *</FieldLabel>
        <Input
          type="password"
          required
          minLength={8}
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          className="h-10"
        />
      </div>

      <Button type="submit" disabled={loading} className="w-full h-10">
        {loading ? "Konto wird eingerichtet…" : "Einladung annehmen & starten"}
      </Button>
    </form>
  );
}
