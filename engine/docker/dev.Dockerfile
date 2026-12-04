# Build image for engine/: Rust stable + wasm32 target + wasm-pack + a TTF font for the sim chart.
# docker build --network host -t hacek-engine-dev -f engine/docker/dev.Dockerfile engine/docker
FROM rust:1-bookworm
RUN apt-get update \
 && apt-get install -y --no-install-recommends fonts-dejavu-core \
 && rm -rf /var/lib/apt/lists/*
RUN rustup target add wasm32-unknown-unknown \
 && rustup component add clippy \
 && cargo install wasm-pack --locked \
 && rm -rf /usr/local/cargo/registry
# Named volumes mounted here are seeded from the image, so make them writable for --user.
RUN mkdir -p /usr/local/cargo/registry /target /home/dev \
 && chmod 1777 /usr/local/cargo/registry /target /home/dev
ENV CARGO_TARGET_DIR=/target HOME=/home/dev
