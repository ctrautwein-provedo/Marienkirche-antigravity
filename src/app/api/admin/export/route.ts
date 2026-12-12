import { NextResponse } from "next/server";
import { getParishStore } from "@/lib/data";

export async function GET() {
  const store = getParishStore();
  const user = await store.getCurrentUser();
  if (!user || !user.isAdmin) {
    return NextResponse.json({ error: "Forbidden" }, { status: 403 });
  }

  const payload = await store.exportAllDataForAdmin(user);
  return new NextResponse(JSON.stringify(payload, null, 2), {
    status: 200,
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      "Content-Disposition": `attachment; filename="gemeindeapp-export-${new Date()
        .toISOString()
        .slice(0, 10)}.json"`,
    },
  });
}
