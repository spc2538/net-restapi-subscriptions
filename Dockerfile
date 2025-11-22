FROM mcr.microsoft.com/dotnet/sdk:9.0

RUN apt-get update && \
    apt-get install -y vim git curl wget mariadb-client redis-tools gdu && \
    apt-get clean && \
    rm -rf /var/lib/apt/lists/*

WORKDIR /opt/core

CMD ["bash"]
