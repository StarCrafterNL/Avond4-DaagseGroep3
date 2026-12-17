const statusKlassen = {
  Betaald: 'bg-success',
  Openstaand: 'bg-warning text-dark',
  Mislukt: 'bg-danger',
  Geannuleerd: 'bg-secondary'
};

export default function LeerlingenTabel({ leerlingen }) {
  if (leerlingen.length === 0) {
    return (
      <div className="alert alert-info">
        Geen ingeschreven leerlingen gevonden voor deze filterinstellingen.
      </div>
    );
  }

  return (
    <div className="table-responsive">
      <table className="table table-bordered align-middle mt-2">
        <thead className="table-light">
          <tr>
            <th>#</th>
            <th>Leerling</th>
            <th>Groep</th>
            <th>Evenement</th>
            <th>Afstand</th>
            <th>Status</th>
            <th>Acties</th>
          </tr>
        </thead>
        <tbody>
          {leerlingen.map((item) => (
            <tr key={item.id}>
              <td>{item.id}</td>
              <td><strong>{item.leerlingNaam}</strong></td>
              <td>{item.groep}</td>
              <td>{item.evenementNaam || '-'}</td>
              <td>{item.afstandKm ? `${item.afstandKm} km` : '-'}</td>
              <td>
                <span className={`badge ${statusKlassen[item.status] || 'bg-secondary'}`}>
                  {item.status}
                </span>
              </td>
              <td>
                <a href={`/School/Details/${item.id}`}
                   className="btn btn-sm btn-outline-primary me-2">
                  Details
                </a>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}