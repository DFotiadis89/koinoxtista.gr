CREATE TABLE IF NOT EXISTS accounts (
    id uuid PRIMARY KEY,
    login text NOT NULL UNIQUE,
    password_hash text NOT NULL
);
CREATE TABLE IF NOT EXISTS communities (
    id uuid PRIMARY KEY,
    state jsonb NOT NULL
);
CREATE TABLE IF NOT EXISTS access_index (
    person uuid NOT NULL REFERENCES accounts(id),
    community uuid NOT NULL REFERENCES communities(id),
    PRIMARY KEY (person, community)
);
