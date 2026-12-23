# PNQL: Petri-net-based Q-learning scheduling (IROS 2024), CPU only.
#
# Build:
#   docker build -t osrr/pnoptimizer__pnql:demo .
# Demo (unmodified program on its default net, then repeated trainings against the exact optimum):
#   docker run --rm osrr/pnoptimizer__pnql:demo
# Any bundled net (prefix of the *_init.txt / *_matrix.txt pair), number of independent trainings:
#   docker run --rm osrr/pnoptimizer__pnql:demo bench train ChenFig6_111 10
#   docker run --rm osrr/pnoptimizer__pnql:demo bench optimum ChenFig6_111
#   docker run --rm osrr/pnoptimizer__pnql:demo bench random ChenFig6_111 10000
# Keep the output files: -e OUT_DIR=/out -v <empty folder writable by uid 1000>:/out

FROM mcr.microsoft.com/dotnet/sdk:6.0 AS build
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
WORKDIR /src
COPY PNQL/Main.cs PNQL/PNQL.cs PNQL/PNQL.csproj PNQL/
COPY docker/Bench.cs docker/PnqlBench.csproj docker/
RUN dotnet publish PNQL/PNQL.csproj -c Release -o /opt/pnql \
 && dotnet publish docker/PnqlBench.csproj -c Release -o /opt/bench

FROM mcr.microsoft.com/dotnet/runtime:6.0
ENV DOTNET_EnableDiagnostics=0
COPY --from=build /opt/pnql /opt/pnql
COPY --from=build /opt/bench /opt/bench
COPY PNQL/bin/Debug/net6.0/ /opt/nets/
COPY docker/run_demo.sh /usr/local/bin/run_demo
COPY docker/bench.sh /usr/local/bin/bench
RUN chmod 755 /usr/local/bin/run_demo /usr/local/bin/bench \
 && useradd --create-home --uid 1000 pnql
USER pnql
WORKDIR /home/pnql
CMD ["run_demo"]
