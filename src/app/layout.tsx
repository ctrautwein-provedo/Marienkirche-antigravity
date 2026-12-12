import type { Metadata } from "next";
import localFont from "next/font/local";
import type { ReactNode } from "react";
import { ThemeProvider } from "@/components/providers/ThemeProvider";
import "./globals.css";

const plusJakartaSans = localFont({
  src: [
    {
      path: "./fonts/plus-jakarta-sans-latin-ext-wght-normal.woff2",
      weight: "200 800",
      style: "normal",
    },
    {
      path: "./fonts/plus-jakarta-sans-latin-wght-normal.woff2",
      weight: "200 800",
      style: "normal",
    },
    {
      path: "./fonts/plus-jakarta-sans-latin-wght-italic.woff2",
      weight: "200 800",
      style: "italic",
    },
  ],
  variable: "--font-sans",
  display: "swap",
  fallback: ["system-ui", "-apple-system", "Segoe UI", "sans-serif"],
});

export const metadata: Metadata = {
  title: {
    default: "Marienkirche Portal – GemeindeApp",
    template: "%s · Marienkirche Portal",
  },
  description:
    "Internes Gemeindeportal der Ev.-Luth. Marienkirchgemeinde Leipzig-Stötteritz für Gottesdienste, Termine, Gruppen, Wiki und Austausch.",
  icons: {
    icon: "/favicon.svg",
  },
};

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="de" suppressHydrationWarning className={plusJakartaSans.variable}>
      <body className="min-h-screen bg-[var(--bg-canvas)] text-[var(--text-main)]">
        <ThemeProvider>{children}</ThemeProvider>
      </body>
    </html>
  );
}
