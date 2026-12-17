export default function StempelkaartTeller({ aantalGefilterd }) {
  return (
    <div className="row g-3 mb-4">
      <div className="col-md-6">
        <div className="card border-success h-100">
          <div className="card-body">
            <h6 className="text-muted mb-1">
              Benodigde stempelkaarten
            </h6>
            <h3 className="mb-0 text-success">
              {aantalGefilterd} {aantalGefilterd === 1 ? 'kaart' : 'kaarten'}
            </h3>
          </div>
        </div>
      </div>
    </div>
  );
}