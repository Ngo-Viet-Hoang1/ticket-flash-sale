const HOW_IT_WORKS_STEPS = [
  {
    number: "1",
    title: "Find an Event",
    description:
      "Browse upcoming concerts, matches, and festivals by category or date.",
  },
  {
    number: "2",
    title: "Choose a Section",
    description:
      "Compare price zones and availability directly on the stadium map.",
  },
  {
    number: "3",
    title: "Pick Your Seats",
    description:
      "Select up to 4 available seats together with clear pitch orientation.",
  },
  {
    number: "4",
    title: "Checkout & QR Entry",
    description:
      "Complete payment within the 5-minute hold and receive your digital QR ticket.",
  },
];

export function HomeHowItWorks() {
  return (
    <section className="border-t border-border bg-muted/40 py-14 sm:py-16">
      <div className="mx-auto max-w-7xl space-y-10 px-4 sm:px-6 lg:px-8">
        <div className="max-w-2xl space-y-2 text-left sm:mx-auto sm:text-center">
          <p className="text-xs font-bold uppercase tracking-widest text-primary">
            How Booking Works
          </p>
          <h2 className="text-2xl font-black tracking-tight text-foreground sm:text-3xl">
            Book your seats in four simple steps
          </h2>
        </div>

        <div className="grid grid-cols-1 gap-8 sm:grid-cols-2 lg:grid-cols-4">
          {HOW_IT_WORKS_STEPS.map((step) => (
            <div key={step.number} className="space-y-2.5">
              <div className="flex h-10 w-10 items-center justify-center rounded-full border border-primary/25 bg-primary/10 font-mono text-sm font-black text-primary">
                {step.number}
              </div>
              <h3 className="text-base font-extrabold text-foreground">{step.title}</h3>
              <p className="text-xs leading-relaxed text-muted-foreground">
                {step.description}
              </p>
            </div>
          ))}
        </div>
      </div>
    </section>
  );
}
