import { useEffect, useState } from 'react';
import StempelkaartTeller from './StempelkaartTeller';
import FilterBalk from './FilterBalk';
import LeerlingenTabel from './LeerlingenTabel';

export default function SchoolDashboard({ schoolNaam }) {
  const [inschrijvingen, setInschrijvingen] = useState([]);
  const [zoekterm, setZoekterm] = useState('');
  const [geselecteerdeGroep, setGeselecteerdeGroep] = useState('');
  const [geselecteerdeAfstand, setGeselecteerdeAfstand] = useState('');
  const [geselecteerdEvenement, setGeselecteerdEvenement] = useState('');
  const [laden, setLaden] = useState(true);
  const [foutmelding, setFoutmelding] = useState('');

  useEffect(() => {
    fetch('/api/school/inschrijvingen', { credentials: 'same-origin' })
      .then((res) => {
        if (!res.ok) throw new Error('Kan inschrijvingen niet ophalen (geen toegang).');
        return res.json();
      })
      .then((data) => {
        setInschrijvingen(data);
        setLaden(false);
      })
      .catch((err) => {
        setFoutmelding(err.message);
        setLaden(false);
      });
  }, []);

  // Derived state tijdens render (geen dubbele useState)
  const beschikbareGroepen = [...new Set(inschrijvingen.map((i) => i.groep).filter(Boolean))].sort();
  const beschikbareAfstanden = [...new Set(inschrijvingen.map((i) => i.afstandKm).filter((km) => km > 0))].sort((a, b) => a - b);
  const beschikbareEvenementen = [
  ...new Map(
    inschrijvingen.map((i) => [
      i.evenementId,
      { id: i.evenementId, naam: i.evenementNaam }
    ])
  ).values()
].sort((a, b) => a.naam.localeCompare(b.naam));

  const gefilterdeLeerlingen = inschrijvingen.filter((item) => {
    const matchNaam = (item.leerlingNaam || '').toLowerCase().includes(zoekterm.toLowerCase());
    const matchGroep = !geselecteerdeGroep || item.groep === geselecteerdeGroep;
    const matchAfstand = !geselecteerdeAfstand || String(item.afstandKm) === geselecteerdeAfstand;
    const matchEvenement =
  !geselecteerdEvenement ||
  String(item.evenementId) === geselecteerdEvenement;

return matchNaam && matchGroep && matchAfstand && matchEvenement;
  });
const gefilterdeStempelkaarten = gefilterdeLeerlingen.filter(
  (item) => item.status === 'Betaald'
).length;
const isGefilterd = Boolean(
  zoekterm ||
  geselecteerdeGroep ||
  geselecteerdeAfstand ||
  geselecteerdEvenement
);
  function handleReset() {
  setZoekterm('');
  setGeselecteerdeGroep('');
  setGeselecteerdeAfstand('');
  setGeselecteerdEvenement('');
}



  if (laden) return <p className="text-muted">Leerlingenoverzicht laden...</p>;
  if (foutmelding) return <div className="alert alert-danger">{foutmelding}</div>;

  return (
    <div className="mt-4">
      <h4>Ingeschreven leerlingen van {schoolNaam}</h4>
      <StempelkaartTeller
  aantalGefilterd={gefilterdeStempelkaarten}
/>
      <FilterBalk
  zoekterm={zoekterm}
  geselecteerdeGroep={geselecteerdeGroep}
  geselecteerdeAfstand={geselecteerdeAfstand}
  geselecteerdEvenement={geselecteerdEvenement}
  beschikbareGroepen={beschikbareGroepen}
  beschikbareAfstanden={beschikbareAfstanden}
  beschikbareEvenementen={beschikbareEvenementen}
  onZoekChange={setZoekterm}
  onGroepChange={setGeselecteerdeGroep}
  onAfstandChange={setGeselecteerdeAfstand}
  onEvenementChange={setGeselecteerdEvenement}
  onReset={handleReset}
/>
      <LeerlingenTabel
  leerlingen={gefilterdeLeerlingen}
/>
    </div>
  );
}