import type { Metadata } from "next";
import { Geist } from "next/font/google";
import { AppChrome } from "@/components/shell/app-chrome";
import { AuthGate, AuthProvider } from "@/components/shell/auth-gate";
import "./globals.css";

const geistSans = Geist({
  variable: "--font-geist-sans",
  subsets: ["latin"],
});

export const metadata: Metadata = {
  title: {
    default: "DEM",
    template: "%s · DEM",
  },
  description: "Console DEM Codetex",
  robots: { index: false, follow: false },
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="it" className={`${geistSans.variable} h-full antialiased`}>
      <body>
        <AuthProvider>
          <div className="app-frame">
            <a className="skip-link" href="#contenuto">
              Vai al contenuto
            </a>
            <AppChrome />
            <AuthGate>
              <div className="shell" id="contenuto">
                {children}
              </div>
            </AuthGate>
          </div>
        </AuthProvider>
      </body>
    </html>
  );
}
