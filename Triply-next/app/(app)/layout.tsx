import MainNav from "@/app/components/MainNav";

export default function AppLayout({ children }: { children: React.ReactNode }) {
  return (
    <>
      <MainNav />
      <main className="min-h-[calc(100vh-4rem)] bg-[linear-gradient(180deg,rgba(255,255,255,0.18),rgba(244,238,230,0.72))]">
        {children}
      </main>
    </>
  );
}
